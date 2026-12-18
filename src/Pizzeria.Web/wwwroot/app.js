'use strict';

const $ = id => document.getElementById(id);
const soles = n => 'S/ ' + Number(n).toFixed(2);
// Mismas reglas que ServicioPedidos (el servidor vuelve a validarlas).
const DELIVERY = 5, MINIMO_GRATIS = 60, MINIMO_DELIVERY = 20;
const ESTILO = {
  AME: { emoji: '🍕', desc: 'Jamón, mozzarella y salsa de tomate de la casa.' },
  HAW: { emoji: '🍍', desc: 'Jamón, piña dorada y mozzarella.' },
  PEP: { emoji: '🌶️', desc: 'Doble pepperoni y orégano.', tag: 'MÁS PEDIDA' },
  VEG: { emoji: '🥦', desc: 'Pimiento, champiñones, aceitunas y cebolla.' },
  CHI: { emoji: '🥩', desc: 'Lomo saltado, cebolla roja y ají amarillo.', tag: 'DE LA CASA' }
};
let usuario = null, menu = [], carrito = [], entrega = 'RecojoEnLocal';
const eleccion = {};

// Evita que un texto se interprete como HTML (protección XSS al pintar datos).
const esc = t => String(t ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

async function api(url, opciones) {
  const r = await fetch(url, { headers: { 'Content-Type': 'application/json' }, credentials: 'same-origin', ...opciones });
  if (r.status === 401) throw new Error('Tu sesión terminó. Vuelve a iniciar sesión.');
  const datos = await r.json().catch(() => ({}));
  if (!r.ok) throw new Error(datos.mensaje || 'Ocurrió un error');
  return datos;
}
function mostrar(el, texto, ok) { el.textContent = texto; el.className = 'msg ' + (ok ? 'ok' : 'error'); }
let toastTimer;
let toastAccion = null;
function toast(texto, error, accion) {
  const t = $('toast');
  t.textContent = texto;
  toastAccion = accion || null;
  if (accion) {
    const b = document.createElement('button');
    b.className = 'toast-accion'; b.dataset.accion = 'toast'; b.textContent = accion.etiqueta;
    t.appendChild(b);
  }
  t.className = 'toast visible' + (error ? ' error' : '') + (accion ? ' con-accion' : '');
  clearTimeout(toastTimer); toastTimer = setTimeout(() => { t.className = 'toast'; toastAccion = null; }, accion ? 6000 : 3200);
}

// ---------- Sesión ----------
async function login() {
  try {
    usuario = await api('/api/login', { method: 'POST', body: JSON.stringify({ usuario: $('usuario').value, contrasena: $('contrasena').value }) });
    $('contrasena').value = '';
    entrar();
  } catch (e) { mostrar($('msgLogin'), e.message, false); }
}
$('btnLogin').addEventListener('click', login);
$('contrasena').addEventListener('keydown', e => { if (e.key === 'Enter') login(); });
$('btnRegistro').addEventListener('click', async () => {
  try {
    const r = await api('/api/registro', { method: 'POST', body: JSON.stringify({ usuario: $('usuario').value, contrasena: $('contrasena').value }) });
    mostrar($('msgLogin'), r.mensaje + '. Ahora pulsa Entrar.', true);
  } catch (e) { mostrar($('msgLogin'), e.message, false); }
});
async function salir() {
  await fetch('/api/logout', { method: 'POST', credentials: 'same-origin' });
  location.reload();
}

async function entrar() {
  $('vistaLogin').classList.add('oculto');
  const inicial = esc(usuario.nombreUsuario.charAt(0).toUpperCase());
  $('sesion').innerHTML = `<div class="avatar">${inicial}</div><span class="nombre">${esc(usuario.nombreUsuario)}</span><button class="btn-texto" data-accion="salir">Salir</button>`;
  if (usuario.rol === 'Administrador') {
    $('vistaAdmin').classList.remove('oculto');
    cargarReporte();
  } else {
    $('vistaCliente').classList.remove('oculto');
    $('saludoTitulo').textContent = `Hola, ${usuario.nombreUsuario}. ¿Qué se te antoja hoy?`;
    await cargarMenu();
    cargarHistorial();
  }
}

// ---------- Pestañas ----------
document.querySelectorAll('.tab').forEach(b => b.addEventListener('click', () => {
  document.querySelectorAll('.tab').forEach(x => x.classList.toggle('activa', x === b));
  $('tabMenu').classList.toggle('oculto', b.dataset.tab !== 'tabMenu');
  $('tabHistorial').classList.toggle('oculto', b.dataset.tab !== 'tabHistorial');
  if (b.dataset.tab === 'tabHistorial') cargarHistorial();
}));

// ---------- Menú ----------
const precio = (p, t) => t === 'Personal' ? p.precioPersonal : t === 'Mediana' ? p.precioMediana : p.precioFamiliar;

async function cargarMenu() {
  menu = await api('/api/menu');
  menu.forEach(p => eleccion[p.codigo] = { tamano: 'Mediana', cantidad: 1 });
  pintarMenu();
}
function pintarMenu() {
  $('menu').innerHTML = menu.map(p => {
    const e = ESTILO[p.codigo] || { emoji: '🍕', desc: '' };
    const sel = eleccion[p.codigo];
    const c = esc(p.codigo);
    const boton = t => `<button class="tamano ${sel.tamano === t ? 'sel' : ''}" data-accion="tamano" data-codigo="${c}" data-tamano="${t}"><b>${soles(precio(p, t))}</b>${t}</button>`;
    return `<article class="pizza">
      <div class="pizza-foto f-${c}">${e.tag ? `<span class="etiqueta">${e.tag}</span>` : ''}${e.emoji}</div>
      <div class="pizza-cuerpo">
        <h3>${esc(p.nombre)}</h3>
        <p class="desc">${e.desc}</p>
        <div class="tamanos">${boton('Personal')}${boton('Mediana')}${boton('Familiar')}</div>
        <div class="pie-pizza">
          <div class="contador"><button data-accion="cantidad" data-codigo="${c}" data-delta="-1" aria-label="Menos">−</button><span>${sel.cantidad}</span><button data-accion="cantidad" data-codigo="${c}" data-delta="1" aria-label="Más">+</button></div>
          <button class="btn" data-accion="agregar" data-codigo="${c}">Agregar · ${soles(precio(p, sel.tamano) * sel.cantidad)}</button>
        </div>
      </div>
    </article>`;
  }).join('');
}

// ---------- Carrito ----------
function agregar(codigo) {
  const { tamano, cantidad } = eleccion[codigo];
  const existente = carrito.find(l => l.codigoPizza === codigo && l.tamano === tamano);
  if (existente) existente.cantidad += cantidad; else carrito.push({ codigoPizza: codigo, tamano, cantidad });
  eleccion[codigo].cantidad = 1;
  pintarMenu(); pintarCarrito();
  toast(`Agregaste ${cantidad} × ${menu.find(p => p.codigo === codigo).nombre} ${tamano.toLowerCase()}`);
}

function pintarCarrito() {
  const piezas = carrito.reduce((s, l) => s + l.cantidad, 0);
  $('badge').textContent = piezas;
  $('badge').classList.toggle('oculto', piezas === 0);
  $('carritoVacio').classList.toggle('oculto', carrito.length > 0);
  $('btnVaciar').classList.toggle('oculto', carrito.length === 0);
  $('carrito').innerHTML = carrito.map((l, i) => {
    const p = menu.find(x => x.codigo === l.codigoPizza);
    return `<li class="linea"><div>${l.cantidad} × ${esc(p.nombre)}<small>${l.tamano}</small></div><span class="precio">${soles(precio(p, l.tamano) * l.cantidad)}</span><button class="quitar" data-accion="quitar" data-indice="${i}" aria-label="Quitar">✕</button></li>`;
  }).join('');

  const subtotal = carrito.reduce((s, l) => s + precio(menu.find(x => x.codigo === l.codigoPizza), l.tamano) * l.cantidad, 0);
  const esDelivery = entrega === 'Delivery';
  const bajoMinimo = esDelivery && subtotal > 0 && subtotal < MINIMO_DELIVERY;
  const costo = esDelivery && subtotal > 0 && subtotal < MINIMO_GRATIS ? DELIVERY : 0;
  $('tSubtotal').textContent = soles(subtotal);
  $('tDelivery').textContent = esDelivery ? (costo ? soles(costo) : 'Gratis') : '—';
  $('tTotal').textContent = soles(subtotal + costo);

  const aviso = $('avisoEnvio');
  aviso.classList.remove('alerta');
  if (bajoMinimo) {
    aviso.textContent = `El pedido mínimo para delivery es ${soles(MINIMO_DELIVERY)}. Te faltan ${soles(MINIMO_DELIVERY - subtotal)}.`;
    aviso.classList.add('alerta');
    aviso.classList.remove('oculto');
  } else if (esDelivery && subtotal > 0 && subtotal < MINIMO_GRATIS) {
    aviso.textContent = `Te faltan ${soles(MINIMO_GRATIS - subtotal)} para tener delivery gratis.`;
    aviso.classList.remove('oculto');
  } else if (esDelivery && subtotal >= MINIMO_GRATIS) {
    aviso.textContent = '¡Tu delivery es gratis! 🎉';
    aviso.classList.remove('oculto');
  } else aviso.classList.add('oculto');

  $('btnPedir').disabled = carrito.length === 0 || bajoMinimo;
}

document.querySelectorAll('#selEntrega button').forEach(b => b.addEventListener('click', () => {
  entrega = b.dataset.entrega;
  document.querySelectorAll('#selEntrega button').forEach(x => x.classList.toggle('sel', x === b));
  $('campoDireccion').classList.toggle('oculto', entrega !== 'Delivery');
  pintarCarrito();
}));

$('btnPedir').addEventListener('click', async () => {
  $('btnPedir').disabled = true;
  try {
    const r = await api('/api/pedidos', { method: 'POST', body: JSON.stringify({ lineas: carrito, tipoEntrega: entrega, direccion: $('direccion').value }) });
    carrito = []; pintarCarrito(); $('msgPedido').textContent = '';
    toast('✅ ' + r.mensaje);
    cargarHistorial();
  } catch (e) {
    mostrar($('msgPedido'), e.message, false);
    pintarCarrito();
  }
});

// ---------- Historial ----------
let historial = [];
async function cargarHistorial() {
  const pedidos = historial = await api('/api/pedidos/mios');
  $('historialVacio').classList.toggle('oculto', pedidos.length > 0);
  $('tablaHistorial').classList.toggle('oculto', pedidos.length === 0);
  $('tablaHistorial').tBodies[0].innerHTML = pedidos.map(p => `<tr>
    <td><b>#${p.id}</b></td>
    <td>${new Date(p.fecha).toLocaleString('es-PE', { dateStyle: 'medium', timeStyle: 'short' })}</td>
    <td>${p.tipoEntrega === 'Delivery' ? '🛵 Delivery' : '🏠 Recojo en local'}</td>
    <td class="num">${p.cantidadPizzas}</td>
    <td class="num"><b>${soles(p.total)}</b></td>
    <td><span class="estado ${esc(p.estado)}">${esc(p.estado)}</span></td>
    <td class="num acciones"><button class="btn-mini repetir" data-accion="repetir" data-id="${p.id}">Repetir</button>${p.estado === 'Registrado' ? `<button class="btn-mini" data-accion="cancelar" data-id="${p.id}">Cancelar</button>` : ''}</td>
  </tr>`).join('');
}
// Heurística 7 (flexibilidad y eficiencia): volver a pedir lo mismo con un clic.
function repetir(id) {
  const p = historial.find(x => x.id === id);
  if (!p) return;
  carrito = p.lineas.map(l => ({ codigoPizza: l.codigoPizza, tamano: l.tamano, cantidad: l.cantidad }));
  document.querySelector(`#selEntrega [data-entrega="${p.tipoEntrega}"]`).click();
  if (p.direccion) $('direccion').value = p.direccion;
  document.querySelector('[data-tab="tabMenu"]').click();
  pintarCarrito();
  toast(`Cargamos tu pedido #${id} en el carrito. Revísalo y confirma.`);
}

// Heurística 3 (control y libertad): vaciar el carrito, con opción de deshacer.
function vaciar() {
  const respaldo = carrito.slice();
  carrito = []; pintarCarrito();
  toast('Vaciaste el carrito', false, { etiqueta: 'Deshacer', fn: () => { carrito = respaldo; pintarCarrito(); } });
}

async function cancelar(id) {
  if (!confirm(`¿Cancelar el pedido #${id}?`)) return;
  try { await api(`/api/pedidos/${id}/cancelar`, { method: 'POST' }); toast(`Pedido #${id} cancelado`); cargarHistorial(); }
  catch (e) { toast(e.message, true); }
}

// ---------- Reporte del día ----------
async function cargarReporte() {
  const r = await api('/api/reportes/dia');
  $('fechaReporte').textContent = 'Ventas del ' + new Date(r.fecha + 'T12:00:00').toLocaleDateString('es-PE', { weekday: 'long', day: 'numeric', month: 'long' });
  const kpi = (icono, etq, val, destacado) => `<div class="kpi ${destacado ? 'destacado' : ''}"><div class="icono">${icono}</div><div class="etq">${etq}</div><div class="val">${esc(val)}</div></div>`;
  $('kpis').innerHTML =
    kpi('💰', 'Total vendido', soles(r.totalVendido), true) +
    kpi('🧾', 'Pedidos', r.cantidadPedidos) +
    kpi('🛵', 'Delivery', r.pedidosDelivery) +
    kpi('🏠', 'Recojo en local', r.pedidosLocal) +
    kpi('🏆', 'Más vendida', r.pizzaMasVendida ?? '—') +
    kpi('✕', 'Cancelados', r.pedidosCancelados);
}
$('btnRefrescar').addEventListener('click', cargarReporte);

// ---------- Un solo manejador para todos los botones generados (sin onclick en el HTML) ----------
document.addEventListener('click', e => {
  const b = e.target.closest('[data-accion]');
  if (!b) return;
  const d = b.dataset;
  switch (d.accion) {
    case 'tamano': eleccion[d.codigo].tamano = d.tamano; pintarMenu(); break;
    case 'cantidad': eleccion[d.codigo].cantidad = Math.max(1, Math.min(20, eleccion[d.codigo].cantidad + Number(d.delta))); pintarMenu(); break;
    case 'agregar': agregar(d.codigo); break;
    case 'quitar': carrito.splice(Number(d.indice), 1); pintarCarrito(); break;
    case 'cancelar': cancelar(Number(d.id)); break;
    case 'repetir': repetir(Number(d.id)); break;
    case 'vaciar': vaciar(); break;
    case 'toast': if (toastAccion) { toastAccion.fn(); toastAccion = null; $('toast').className = 'toast'; } break;
    case 'salir': salir(); break;
  }
});

// Si ya hay una sesión abierta (cookie), entrar directo.
(async () => {
  try { usuario = await api('/api/sesion'); entrar(); } catch { /* sin sesión: se queda en el login */ }
})();
