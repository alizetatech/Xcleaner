<p align="center">
  <img src="docs/banner.svg" alt="Xclener Cover" width="100%" />
</p>

# Xclener

![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64)-0EA5E9?style=flat-square)
![Framework](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-10B981?style=flat-square)

**Xclener** es una suite nativa de limpieza, optimización y diagnóstico para Windows construida con **C# / .NET 10 (WPF)**, diseñada con un enfoque de seguridad (*Dry-Run* antes de eliminar) y una interfaz oscura moderna.

## Características principales

- **Limpieza segura:** Analiza y limpia archivos temporales de usuario (`%TEMP%`), `Windows\Temp`, caché de miniaturas, `CrashDumps`, caché de navegadores (Edge, Chrome, Brave) y la Papelera de reciclaje, omitiendo archivos en uso sin interrumpir el proceso.
- **Archivos grandes:** Escanea cualquier carpeta para localizar archivos por encima de un umbral configurable (`50 MB` a `1 GB`), abrir su ubicación o eliminarlos con confirmación.
- **Buscador de duplicados:** Agrupa archivos por tamaño exacto y verifica su contenido mediante **SHA-256** para detectar copias idénticas y recuperar espacio.
- **Inicio de Windows:** Lista programas registrados en `HKCU` / `HKLM` y permite habilitar o deshabilitar entradas de usuario de forma segura.
- **Desinstalador inteligente (`Programas`):** Lista aplicaciones instaladas, lanza su desinstalador oficial y detecta carpetas residuales huérfanas para limpiarlas bajo confirmación.
- **Monitor del sistema:** Visualización en tiempo real de **CPU (%)**, **Memoria RAM** y **Unidades de Disco Duro** mediante APIs nativas de Windows.
- **Lista blanca / Exclusiones:** Persistencia en JSON (`%APPDATA%\Xclener\exclusions.json`) para proteger rutas o patrones (ej. `*.log`).
- **Agentes IA (Gemini / OpenAI):** Pipeline de 3 agentes especializados (Auditor de Almacenamiento, Analista de Inicio y Juez) que evalúan únicamente metadatos del sistema y emiten un **Veredicto Final** con puntuación de salud (0–100) y plan de acción.

## Estructura del proyecto

```text
Xclener/
├── src/
│   ├── Xclener.Core/        # Motor de escaneo, limpieza, métricas Win32 y agentes IA
│   └── Xclener.App/         # Interfaz WPF (.NET 10) con tema ModernDark y MVVM
├── tests/
│   └── Xclener.Core.Tests/  # Pruebas unitarias (xUnit)
├── publish-portable.ps1     # Script para generar ejecutable portable single-file
└── Xclener.slnx             # Solución .NET
```

## Requisitos y ejecución

- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/) (para compilar desde código fuente)

```powershell
# Compilar y ejecutar pruebas
dotnet build Xclener.slnx
dotnet test Xclener.slnx --no-build

# Ejecutar la aplicación
dotnet run --project src/Xclener.App

# Generar ejecutable portable (single-file)
.\publish-portable.ps1
```

## Privacidad y seguridad

- Las operaciones de limpieza ejecutan primero un escaneo de solo lectura (*Dry-Run*) y solicitan confirmación antes de eliminar.
- El módulo de **Agentes IA** solo envía resúmenes de metadatos (rutas, tamaños y nombres de entradas de inicio); nunca lee ni envía el contenido de tus archivos, y la API Key no se guarda en disco.

## Licencia

Este proyecto se distribuye bajo la **Licencia MIT**. Consulta el archivo [LICENSE](LICENSE) para más detalles.
