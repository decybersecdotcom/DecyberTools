# V0.9 — Recuperación de actualizaciones complejas

Basada en pruebas reales de V3.6.1.

- Epic Online Services:
  - detecta 1603 aunque WinGet lo encapsule en 0x8A150030;
  - reintenta la desinstalación con UAC.
- PuTTY:
  - si el upgrade falla al desinstalar la versión anterior con 1603,
    ofrece recuperación mediante desinstalación + instalación.
- Proton Pass:
  - 4294967295 / 0xFFFFFFFF se identifica como fallo del desinstalador propietario;
  - no se fuerza una retirada automática potencialmente destructiva;
  - el estado pasa a `Requiere desinstalación manual`.
- Tras fallos, se vuelve a comprobar si la aplicación sigue instalada.
- Nuevos estados:
  - Requiere reparación
  - Instalado · actualización pendiente
  - Instalado · migración pendiente
  - Requiere desinstalación manual
  - Intervención manual

Se mantienen Claude/WSL con reintento UAC y la migración que ya funciona para VeraCrypt.
