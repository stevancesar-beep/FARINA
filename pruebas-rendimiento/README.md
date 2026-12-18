# Pruebas de rendimiento con JMeter

Plan: `farina-carga.jmx`. Cada usuario virtual repite este flujo:
1. ver el menú,
2. iniciar sesión,
3. crear un pedido delivery,
4. ver su historial.

Con la app levantada en http://localhost:5080:

```powershell
# Carga: 50 usuarios, rampa de 10 s, 10 vueltas cada uno
jmeter -n -t farina-carga.jmx -Jhilos=50 -Jrampa=10 -Jvueltas=10 -l carga.jtl -e -o reporte-carga

# Estrés: subir usuarios hasta encontrar el límite
jmeter -n -t farina-carga.jmx -Jhilos=400 -Jrampa=10 -Jvueltas=10 -l estres-400.jtl -e -o reporte-estres-400
```

El reporte HTML queda en la carpeta `-o`.
