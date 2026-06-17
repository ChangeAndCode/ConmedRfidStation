# Instalacion en planta (sin internet)

Puede hacer todo desde **Cursor** o PowerShell. No necesita Visual Studio.

## En su PC de desarrollo (una vez)

1. MongoDB local con catalogo cargado:
   ```powershell
   cd conmedRfidBackend
   npm run seed:legacy
   ```
2. Instale **Inno Setup 6**: https://jrsoftware.org/isdl.php
3. Genere el instalador:
   ```powershell
   cd conmedRfidDesktop\installer
   .\build.ps1
   ```
4. Salida: `installer\output\CONMED-RFID-Setup.exe`

## Contenido de la USB para planta

```
USB/
├── 01-MongoDB/
│   └── mongodb-windows-x86_64-*.msi
└── 02-CONMED-RFID/
    └── CONMED-RFID-Setup.exe
```

## En planta — PC de ESCRITURA

1. Instalar **MongoDB** (Paso 1, MSI).
2. Ejecutar **CONMED-RFID-Setup.exe**.
3. En el wizard elegir **Estacion de escritura**.
4. Al finalizar: seed automatico + acceso directo `CONMED RFID Escritura`.
5. Configurar firewall MongoDB puerto **27017** para la IP de la PC de verificacion.

## En planta — PC de VERIFICACION

1. **No** instalar MongoDB.
2. Ejecutar **CONMED-RFID-Setup.exe**.
3. Elegir **Estacion de verificacion**.
4. Abrir acceso directo `CONMED RFID Verificacion`.
5. **Configurar servidor** → IP fija de la PC de escritura → reiniciar.

## Usuarios iniciales (si el seed no trae usuarios)

- `admin@conmed.com` / `ConmedAdmin2026!`
- `supervisor@conmed.com` / `ConmedSuper2026!`

Cambiar contrasenas despues del primer login.

## Sin Inno Setup

Si `build.ps1` no encuentra ISCC, use la carpeta `installer/staging/app` manualmente o instale Inno Setup y vuelva a ejecutar `build.ps1`.
