# Ensamblador y Cargador-Ligador SIC/XE

Suite desarrollada en **C#** que implementa un **ensamblador completo** y un **cargador-ligador (linker-loader) de dos pasos** para la arquitectura **SIC/XE** (*Simplified Instructional Computer / Extra Equipment*), disponible tanto en **versión web interactiva** como en **aplicación de escritorio**:

- **Versión Web (`SicXe.Web` + `SicXe.Core`)**: Implementada con **Blazor WebAssembly (.NET 10)**, ejecuta el ensamblador, **ANTLR4** y el cargador-ligador directamente en el navegador del usuario (100% del lado del cliente, sin backend) y está conectada a **Cloudflare** para compilación y despliegue automático de activos estáticos SPA (`cloudflare-build.sh` y `wrangler.jsonc`).
- **Versión de Escritorio (`ProyectoSoftwareSistemas`)**: Implementada en **C# (.NET Framework 4.7.2)** con **Windows Forms**, incluye exportación automática de reportes detallados a **Excel (`.xlsx`)** mediante **ClosedXML** y generación local de archivos objeto (`.obj`).

Ambas versiones utilizan **ANTLR4** para el análisis léxico y sintáctico del código ensamblador, soportan **bloques de programa (`USE`)**, **secciones de control (`CSECT`, `EXTDEF`, `EXTREF`)**, **evaluación de expresiones algebraicas con símbolos relativos y externos**, generación de **archivos objeto (`.obj`)** por sección y simulación visual del **mapa de memoria física** tras la relocalización y ligado.

---

## Tabla de contenidos

- [Características principales](#características-principales)
- [Versión Web (Blazor WebAssembly) y despliegue en Cloudflare](#versión-web-blazor-webassembly-y-despliegue-en-cloudflare)
- [Arquitectura y flujo de procesamiento](#arquitectura-y-flujo-de-procesamiento)
- [Estructura del proyecto](#estructura-del-proyecto)
- [Especificación técnica del ensamblador](#especificación-técnica-del-ensamblador)
  - [Gramática ANTLR4 y sintaxis léxica](#gramática-antlr4-y-sintaxis-léxica)
  - [Instrucciones y formatos soportados](#instrucciones-y-formatos-soportados)
  - [Registros SIC/XE](#registros-sicxe)
  - [Modos de direccionamiento](#modos-de-direccionamiento)
  - [Directivas soportadas](#directivas-soportadas)
  - [Evaluador de expresiones](#evaluador-de-expresiones)
  - [Estructura del programa objeto](#estructura-del-programa-objeto)
  - [Gestión de errores](#gestión-de-errores)
- [Cargador-Ligador de dos pasos](#cargador-ligador-de-dos-pasos)
- [Interfaz gráfica de escritorio (Windows Forms)](#interfaz-gráfica-de-escritorio-windows-forms)
- [Archivos de salida generados](#archivos-de-salida-generados)
- [Requisitos, instalación y ejecución](#requisitos-instalación-y-ejecución)
- [Ejemplos incluidos](#ejemplos-incluidos)
- [Dependencias](#dependencias)

---

## Características principales

- **Aplicación Web en Blazor WebAssembly + Cloudflare**: Ejecución nativa de C# y ANTLR4 en el navegador sin necesidad de instalar Visual Studio ni Windows. Incluye editor estilo IDE con números de línea, ejemplos precargados, subida de archivos `.asm`/`.txt` y `.obj`, descarga directa de módulos `.obj`, flujo guiado de 2 pasos para el Cargador-Ligador, tutorial interactivo integrado y despliegue continuo conectado a **Cloudflare** mediante `cloudflare-build.sh` y `wrangler.jsonc`.
- **Análisis léxico y sintáctico con ANTLR4**: Gramática formal definida en [`SICXE.g`](ProyectoSoftwareSistemas/SICXE.g) con *listeners* personalizados para reportar errores léxicos y sintácticos con línea, columna y token conflictivo.
- **Ensamblador multipasada completo**:
  - **Pasada 1**: Construcción del archivo intermedio, cálculo del contador de programa (`LOCCTR` / `P.C.`), gestión de tabla de símbolos (**TABSIM**) y tabla de bloques (**TABBLK**) independientes por cada sección de control.
  - **Pasada 2**: Generación de código objeto para instrucciones de **Formato 1, 2, 3 y 4 (`+`)**, así como directivas `WORD` y `BYTE`, incluyendo cálculo automático de bits `n, i, x, b, p, e`, direccionamiento relativo al PC y relativo a base (`BASE`/`NOBASE`), y banderas de modificación (`*R`, `*SE`).
  - **Pasada 3**: Generación de registros del programa objeto (**`H`**, **`D`**, **`R`**, **`T`**, **`M`**, **`E`**) por cada sección de control.
- **Bloques de programa (`USE`)**: Soporte para múltiples bloques por sección (con bloque `DEFAULT` número `0` creado automáticamente), cálculo de longitudes y direcciones iniciales acumuladas.
- **Secciones de control (`CSECT`)**: Soporte para enlazado modular mediante `CSECT`, `EXTDEF` y `EXTREF`, con tablas `TABSIM` y `TABBLK` aisladas por sección.
- **Evaluador de expresiones algebraicas**: Soporta `+`, `-`, `*`, `/`, paréntesis, signos unarios, constantes decimales y hexadecimales (`H`), contador de programa actual (`*`), seguimiento de relatividad (`RelCount`), propagación de bloques relativos y términos de símbolos externos.
- **Cargador-Ligador de 2 pasos**:
  - **Paso 1**: Carga atómica de módulos `.obj` a partir de una dirección base `DIRPROG`, construcción de la **TABSE** (Tabla de Símbolos Externos) y cálculo del tamaño total del programa.
  - **Paso 2**: Relocalización y ligado en una memoria física simulada con soporte para registros `M` de 5 medios bytes (formato 4) y 6 medios bytes (`WORD`), y visualización en tabla hexadecimal de 16 columnas con resaltado en rojo de los bytes modificados.
- **Exportación automática**:
  - En **Web**: Descarga directa de cada archivo `.obj` por sección desde el navegador y copiado rápido del código fuente o programa objeto al portapapeles.
  - En **Escritorio (WinForms)**: Libro de Excel (`.xlsx`) con archivo intermedio, programas objeto por sección, `TABSIM` y `TABBLK` por sección, más archivos `.obj` independientes en `output/PO/`.

---

## Versión Web (Blazor WebAssembly) y despliegue en Cloudflare

Para que cualquier persona pueda probar el ensamblador y el cargador-ligador directamente desde el navegador sin depender de Windows ni de Visual Studio, se extrajo el motor de negocio a una librería multiplataforma (**`SicXe.Core`**) y se construyó una aplicación web SPA en **Blazor WebAssembly** (**`SicXe.Web`**) en **.NET 10**.

### Capacidades de la interfaz web ([`SicXe.Web/Pages/Home.razor`](SicXe.Web/Pages/Home.razor))

- **Navegación en dos modos**: Pestañas superiores para alternar entre **Ensamblador** y **Cargador-Ligador** (con contador de módulos cargados) y un **Tutorial interactivo de 4 pasos** integrado.
- **Modo Ensamblador**:
  - Barra de **ejemplos precargados** desde `wwwroot/ejemplos/` (`sec1.txt`, `Bloq1.txt`, `COPY.asm`, `EXPR1EXP.txt`, `prog_err.asm`) y botón **Subir `.asm`** para cargar archivos locales.
  - Editor de código con numeración de líneas sincronizada, botones de copiar, limpiar y **▶ Ensamblar**.
  - Tarjetas KPI en tiempo real (**Líneas**, **Secciones**, **Símbolos**, **Módulos `.obj`** y **Estado**).
  - Vistas por pestañas: **Archivo Intermedio**, **TABSIM**, **TABBLK**, **Programa Objeto** (con etiquetas de color por tipo de registro `H/D/R/T/M/E` y descarga individual de `.obj`) y **Errores** (separando errores de ANTLR y del ensamblador).
  - Botón **Ligar módulos →** para enviar directamente los módulos `.obj` generados al Cargador-Ligador en un solo clic.
- **Modo Cargador-Ligador**:
  - Flujo guiado en **2 pasos**: **Paso 1** (configurar `DIRPROG` en hexadecimal, cargar módulos desde el ensamblador o subir archivos `.obj` externos) y **Paso 2** (ejecutar relocalización y ligado).
  - Indicadores KPI de **`DIRPROG`**, **Tamaño Total**, **Dirección de Ejecución (`DIREJ`)** y **Módulos Cargados**.
  - Visualización de módulos cargados, tabla **TABSE** y **Mapa de Memoria Física** de 16 columnas (`0`–`F`) con resaltado en rojo de los bytes modificados por registros `M`.

### Integración y despliegue en Cloudflare

El repositorio está conectado a **Cloudflare** para compilar y publicar automáticamente la aplicación Blazor WebAssembly como sitio estático (SPA):

1. **Script de compilación ([`cloudflare-build.sh`](cloudflare-build.sh))**:
   - Descarga e instala el SDK de **.NET 10** en el entorno de build de Cloudflare (`dotnet-install.sh --channel 10.0`).
   - Ejecuta `dotnet publish SicXe.Web/SicXe.Web.csproj -c Release -o output`, generando los artefactos estáticos de WebAssembly en `./output/wwwroot`.
2. **Configuración de Wrangler ([`wrangler.jsonc`](wrangler.jsonc))**:
   - Define el proyecto `sicxe-compiler` apuntando el directorio de activos estáticos a `./output/wwwroot`.
   - Configura `"not_found_handling": "single-page-application"` para que todas las rutas sean resueltas por Blazor (`index.html`).

```jsonc
{
  "name": "sicxe-compiler",
  "compatibility_date": "2026-01-01",
  "assets": {
    "directory": "./output/wwwroot",
    "not_found_handling": "single-page-application"
  }
}
```

---

## Arquitectura y flujo de procesamiento

```mermaid
flowchart TD
    A["Código fuente SIC/XE (.asm / .txt)"] --> B["ANTLR4: SICXELexer & SICXEParser"]
    B --> C["Pasada 1: GeneradorArchivoIntermedio"]
    C -->|"LineasIntermedias + Secciones (TABSIM, TABBLK)"| D["Pasada 2: GeneradorCodigoObjeto"]
    C -.->|"Expresiones EQU / ORG"| E["EvaluadorExpresiones"]
    D -.->|"Expresiones WORD / F3 / F4"| E
    D -->|"Código Objeto + Banderas (*R, *SE)"| F["Pasada 3: GeneradorProgramaObjeto"]
    F -.->|"Registros M"| E

    subgraph Web["Versión Web — Blazor WebAssembly (.NET 10) en Cloudflare"]
        W1["SicXe.Core (EnsambladorService + MotorCargadorLigador)"]
        W2["SicXe.Web (Home.razor en el navegador)"]
        W3["Descarga de .obj + Mapa de Memoria interactivo"]
        W1 --> W2 --> W3
    end

    subgraph Desktop["Versión de Escritorio — Windows Forms (.NET Framework 4.7.2)"]
        G["InterfazSicXE (DataGridViews con color por sección/bloque)"]
        H["Reporte Excel: output/<nombre>_ArchivoIntermedio.xlsx"]
        I["Archivos Objeto: output/PO/<Seccion>.obj"]
        J["CargadorLigador - Paso 1 y Paso 2 (TABSE + Mapa de Memoria)"]
        I --> J
    end

    F --> W1
    F --> G
    F --> H
    F --> I
```

---

## Estructura del proyecto

```text
SICXE/
├── .gitignore
├── README.md
├── cloudflare-build.sh                          # Script de build para Cloudflare (instala .NET 10 y publica SicXe.Web)
├── wrangler.jsonc                               # Configuración de activos estáticos SPA para Cloudflare (sicxe-compiler)
├── SicXe.Core/                                  # Librería de núcleo (.NET 10) reutilizable para web y consola
│   ├── SicXe.Core.csproj                        # Proyecto C# (.NET 10, Antlr4.Runtime.Standard 4.13.1)
│   ├── EnsambladorService.cs                    # Servicio orquestador de las 3 pasadas y captura de errores ANTLR
│   ├── MotorCargadorLigador.cs                  # Motor del Cargador-Ligador de 2 pasos (TABSE y mapa de memoria)
│   ├── Bloque.cs                                # Modelo de bloque de programa (TABBLK)
│   ├── Simbolo.cs                               # Modelo de símbolo (TABSIM)
│   ├── EvaluadorExpresiones.cs                  # Evaluador algebraico de expresiones
│   ├── GeneradorArchivoIntermedio.cs            # Pasada 1: archivo intermedio, TABSIM y TABBLK
│   ├── GeneradorCodigoObjeto.cs                 # Pasada 2: código objeto formatos 1-4, WORD y BYTE
│   ├── GeneradorProgramaObjeto.cs               # Pasada 3: registros H, D, R, T, M y E
│   └── Antlr/                                   # Lexer, Parser y Listeners generados por ANTLR4
├── SicXe.Web/                                   # Aplicación web SPA en Blazor WebAssembly (.NET 10)
│   ├── SicXe.Web.csproj                         # Proyecto Blazor WebAssembly (referencia a SicXe.Core)
│   ├── Program.cs                               # Registro de servicios (EnsambladorService, MotorCargadorLigador)
│   ├── App.razor                                # Enrutador principal de Blazor
│   ├── _Imports.razor                           # Importaciones globales de Razor
│   ├── Layout/MainLayout.razor                  # Layout base de la aplicación
│   ├── Pages/Home.razor                         # Interfaz completa (Ensamblador, Cargador-Ligador y Tutorial)
│   └── wwwroot/
│       ├── index.html                           # Host HTML, pantalla de carga y helpers JS (copiar/descargar)
│       ├── css/app.css                          # Estilos de la aplicación web
│       └── ejemplos/                            # Ejemplos precargados (sec1.txt, Bloq1.txt, COPY.asm, EXPR1EXP.txt, prog_err.asm)
└── ProyectoSoftwareSistemas/                    # Aplicación de escritorio original (Windows Forms, .NET Framework 4.7.2)
    ├── SICXE.sln                                # Solución de Visual Studio
    ├── ProyectoSoftwareSistemas.csproj          # Proyecto C# (.NET Framework 4.7.2, WinForms)
    ├── packages.config                          # Paquetes NuGet (ANTLR4, ClosedXML, OpenXml, etc.)
    ├── App.config                               # Configuración de la aplicación
    ├── app.manifest                             # Manifiesto de aplicación Windows
    ├── icons8-compilador-64_1.ico               # Ícono de la aplicación
    ├── Program.cs                               # Punto de entrada (inicia InterfazSicXE)
    ├── SICXE.g                                  # Gramática ANTLR4 del lenguaje SIC/XE
    ├── Bloque.cs                                # Modelo de bloque de programa (TABBLK)
    ├── Simbolo.cs                               # Modelo de símbolo (TABSIM)
    ├── EvaluadorExpresiones.cs                  # Parser descendente recursivo de expresiones
    ├── GeneradorArchivoIntermedio.cs            # Pasada 1, gestión de secciones/bloques y exportador Excel
    ├── GeneradorCodigoObjeto.cs                 # Pasada 2: opcodes, formatos 1-4, WORD y BYTE
    ├── GeneradorProgramaObjeto.cs               # Pasada 3: registros H, D, R, T, M y E
    ├── InterfaxSicXE.cs                         # Formulario principal (editor, ensamblado, vistas y exportación .obj)
    ├── InterfaxSicXE.Designer.cs                # Diseño UI de InterfazSicXE
    ├── InterfaxSicXE.resx                       # Recursos de InterfazSicXE
    ├── CargadorLigador.cs                       # Formulario y lógica del Cargador-Ligador de 2 pasos
    ├── CargadorLigador.Designer.cs              # Diseño UI de CargadorLigador
    ├── CargadorLigador.resx                     # Recursos de CargadorLigador
    ├── .antlr/                                  # Código generado por ANTLR4 (Lexer, Parser, Listener, tokens)
    ├── Properties/                              # Metadatos de ensamblado y recursos
    └── bin/Debug/
        ├── input/                               # Programas fuente SIC/XE de prueba (.asm, .txt)
        └── output/                              # Salidas generadas (.xlsx y carpeta PO/ con .obj)
```

### Descripción de clases principales

| Archivo | Clase(s) | Responsabilidad |
| :--- | :--- | :--- |
| [`SicXe.Web/Program.cs`](SicXe.Web/Program.cs) | Punto de entrada WebAssembly | Configura el host de Blazor WebAssembly y registra `EnsambladorService` y `MotorCargadorLigador`. |
| [`SicXe.Web/Pages/Home.razor`](SicXe.Web/Pages/Home.razor) | Componente `Home` | Interfaz web interactiva con editor de código, tablas de resultados, flujo de 2 pasos del Cargador-Ligador, mapa de memoria y tutorial. |
| [`SicXe.Core/EnsambladorService.cs`](SicXe.Core/EnsambladorService.cs) | `EnsambladorService`, `ResultadoEnsamblado` | Orquesta el análisis con ANTLR4 y las 3 pasadas en memoria sin dependencias de WinForms ni sistema de archivos. |
| [`SicXe.Core/MotorCargadorLigador.cs`](SicXe.Core/MotorCargadorLigador.cs) | `MotorCargadorLigador`, `FilaMemoria` | Implementa el Cargador-Ligador de 2 pasos desacoplado de la UI para su uso en Blazor WebAssembly. |
| [`ProyectoSoftwareSistemas/Program.cs`](ProyectoSoftwareSistemas/Program.cs) | `Program` | Punto de entrada de escritorio (`[STAThread]`) que lanza `InterfazSicXE`. |
| [`ProyectoSoftwareSistemas/SICXE.g`](ProyectoSoftwareSistemas/SICXE.g) | Gramática `SICXE` | Define reglas sintácticas y tokens léxicos para instrucciones, directivas, operandos, expresiones, registros y comentarios. |
| [`Bloque.cs`](ProyectoSoftwareSistemas/Bloque.cs) | `Bloque` | Representa un bloque en `TABBLK`: `Numero`, `Nombre`, `Locctr`, `Longitud`, `DirInicial`. |
| [`Simbolo.cs`](ProyectoSoftwareSistemas/Simbolo.cs) | `Simbolo` | Representa un símbolo en `TABSIM`: `Nombre`, `Direccion`, `EsRelativo`, `Tipo` (`R` relativo, `A` absoluto, `E` externo), `Bloque`. |
| [`EvaluadorExpresiones.cs`](ProyectoSoftwareSistemas/EvaluadorExpresiones.cs) | `ResultadoEvaluacion`, `EvaluadorExpresiones` | Evalúa expresiones aritméticas con precedencia, paréntesis, signos unarios, constantes hex/dec, `*`, símbolos locales y externos. |
| [`GeneradorArchivoIntermedio.cs`](ProyectoSoftwareSistemas/GeneradorArchivoIntermedio.cs) | `LineaIntermedia`, `Seccion`, `GeneradorArchivoIntermedio` | Ejecuta la Pasada 1: procesa el árbol de ANTLR4, actualiza `LOCCTR`, construye `TABSIM` y `TABBLK` por sección (y en escritorio genera el reporte `.xlsx` con ClosedXML). |
| [`GeneradorCodigoObjeto.cs`](ProyectoSoftwareSistemas/GeneradorCodigoObjeto.cs) | `GeneradorCodigoObjeto` | Ejecuta la Pasada 2: traduce cada `LineaIntermedia` a su código objeto hexadecimal y agrega banderas de modificación (`*R`, `*SE`). |
| [`GeneradorProgramaObjeto.cs`](ProyectoSoftwareSistemas/GeneradorProgramaObjeto.cs) | `GeneradorProgramaObjeto` | Ejecuta la Pasada 3: construye los registros `H`, `D`, `R`, `T`, `M` y `E` respetando longitudes máximas y cambios de bloque/sección. |
| [`InterfaxSicXE.cs`](ProyectoSoftwareSistemas/InterfaxSicXE.cs) | `InterfazSicXE`, `ParserErrorListener`, `LexerErrorListener` | Interfaz de escritorio principal de edición y ensamblado, visualización de tablas con colores por bloque/sección y escritura de archivos `.obj`. |
| [`CargadorLigador.cs`](ProyectoSoftwareSistemas/CargadorLigador.cs) | `CargadorLigador`, `ElementoTABSE`, `ArchivoObjeto` | Interfaz y lógica de escritorio del Cargador-Ligador de 2 pasos, mantiene la `TABSE`, simula la memoria física y renderiza el mapa hexadecimal. |

---

## Especificación técnica del ensamblador

### Gramática ANTLR4 y sintaxis léxica

Definida en [`SICXE.g`](ProyectoSoftwareSistemas/SICXE.g) con destino `language = CSharp`:

- **Estructura de línea**: `label? statement NEWLINE`, donde `statement` puede ser `extendedInstr` (`+` seguido de formato 3), `instruction` (`f1`, `f2`, `f3`) o `directive`.
- **Comentarios**: Comienzan con `;` y se extienden hasta el final de la línea (`; ~[\r\n]* -> skip`).
- **Espacios en blanco**: Espacios y tabuladores ignorados (`[ \t]+ -> skip`).
- **Identificadores (`ID`)**: `[A-Z][A-Z0-9]*`.
- **Constantes numéricas**:
  - Decimales (`NUMBER`): `[0-9]+`.
  - Hexadecimales (`HEX`): `[0-9A-F]+ 'H'` (en `RESB` y `RESW` también se acepta el prefijo `0X`).
  - Literales de caracteres (`CHAR_LITERAL`): `C'...'`.
  - Literales hexadecimales (`HEX_LITERAL`): `X'...'`.
- **Contador de programa actual**: Token `*` (`MUL`) utilizable dentro de expresiones.

### Instrucciones y formatos soportados

El ensamblador reconoce **59 códigos de operación** SIC/XE en [`GeneradorCodigoObjeto.cs`](ProyectoSoftwareSistemas/GeneradorCodigoObjeto.cs):

#### Formato 1 (1 byte — sin operandos)

| Mnemónico | Opcode | Mnemónico | Opcode | Mnemónico | Opcode |
| :--- | :---: | :--- | :---: | :--- | :---: |
| `FIX` | `C4` | `FLOAT` | `C0` | `HIO` | `F4` |
| `NORM` | `C8` | `SIO` | `F0` | `TIO` | `F8` |

> Si una instrucción de Formato 1 incluye operandos, se marca como error de sintaxis y no incrementa `LOCCTR`.

#### Formato 2 (2 bytes — operaciones con registros/números)

| Sintaxis | Instrucciones y Opcodes | Reglas |
| :--- | :--- | :--- |
| `OPCODE r1` | `CLEAR` (`B4`), `TIXR` (`B8`) | `r2 = 0` |
| `OPCODE r1, r2` | `ADDR` (`90`), `COMPR` (`A0`), `DIVR` (`9C`), `MULR` (`98`), `RMO` (`AC`), `SUBR` (`94`) | Dos registros válidos |
| `OPCODE r1, n` | `SHIFTL` (`A4`), `SHIFTR` (`A8`) | `n` en rango `[0, 15]`; en código objeto se codifica `(n - 1) & 0xF` |
| `OPCODE n` | `SVC` (`B0`) | `n` en rango `[0, 15]` |

#### Formato 3 (3 bytes) y Formato 4 extendido con `+` (4 bytes)

| Mnemónico | Opcode | Mnemónico | Opcode | Mnemónico | Opcode | Mnemónico | Opcode |
| :--- | :---: | :--- | :---: | :--- | :---: | :--- | :---: |
| `ADD` | `18` | `ADDF` | `58` | `AND` | `40` | `COMP` | `28` |
| `COMPF` | `88` | `DIV` | `24` | `DIVF` | `64` | `J` | `3C` |
| `JEQ` | `30` | `JGT` | `34` | `JLT` | `38` | `JSUB` | `48` |
| `LDA` | `00` | `LDB` | `68` | `LDCH` | `50` | `LDF` | `70` |
| `LDL` | `08` | `LDS` | `6C` | `LDT` | `74` | `LDX` | `04` |
| `LPS` | `D0` | `MUL` | `20` | `MULF` | `60` | `OR` | `44` |
| `RD` | `D8` | `RSUB` | `4C` | `STA` | `0C` | `STB` | `78` |
| `STCH` | `54` | `STF` | `80` | `STI` | `D4` | `STL` | `14` |
| `STS` | `7C` | `STSW` | `E8` | `STT` | `84` | `STX` | `10` |
| `SUB` | `1C` | `SUBF` | `5C` | `TD` | `E0` | `TIX` | `2C` |
| `WD` | `DC` | | | | | | |

> **Notas**:
> - `RSUB` en Formato 3 genera directamente `4F0000`.
> - El opcode `SSK` (`EC`) también está registrado en la tabla interna `_opcodes` de `GeneradorCodigoObjeto.cs`.
> - En Formato 4 (`+OPCODE`), `e = 1`, `b = 0`, `p = 0`, la dirección ocupa 20 bits (`0x00000`–`0xFFFFF`), y se añaden las banderas de modificación (`*R`, `*SE`) cuando corresponde.

### Registros SIC/XE

| Registro | Código | Registro | Código | Registro | Código |
| :---: | :---: | :---: | :---: | :---: | :---: |
| `A` | `0` | `B` | `3` | `F` | `6` |
| `X` | `1` | `S` | `4` | `PC` | `8` |
| `L` | `2` | `T` | `5` | `SW` | `9` |

### Modos de direccionamiento

En instrucciones de Formato 3 y 4 se configuran los bits de control `n, i, x, b, p, e`:

| Modo | Sintaxis | Bits `n, i` | Bit `x` | Comportamiento en Formato 3 |
| :--- | :--- | :---: | :---: | :--- |
| **Simple** | `op` | `1, 1` | `0` | Relativo a PC (`p=1`, rango `[-2048, 2047]`); si excede, relativo a Base (`b=1`, rango `[0, 4095]`); si es absoluto, directo (`[0, 4095]`). |
| **Inmediato** | `#op` | `0, 1` | `0` | Si es absoluto, constante directa en `disp` (`[0, 4095]`); si es relativo, calcula desplazamiento relativo a PC o Base. |
| **Indirecto** | `@op` | `1, 0` | `0` | Dirección efectiva relativa a PC, Base o directa según el tipo de expresión. |
| **Indexado** | `op, X` | `1, 1` (o según prefijo) | `1` | Activa el bit `x=1` y evalúa el operando base. |
| **Extendido** | `+OPCODE ...` | Según operando | Según `,X` | Formato 4 (`e=1`, `b=0`, `p=0`), dirección de 20 bits y soporte para símbolos externos. |

### Directivas soportadas

| Directiva | Tamaño en `LOCCTR` | Comportamiento |
| :--- | :---: | :--- |
| `START <hex>` | `0` | Inicializa `LOCCTR` del bloque actual con la dirección hexadecimal indicada y define el nombre del programa principal (etiqueta de `START`). |
| `END [simbolo]` | `0` | Marca el fin del programa. Valida que el símbolo de ejecución (si se indica) exista en la sección principal y lo coloca en el registro `E`. |
| `WORD <expr>` | `+3` | Evalúa la expresión (24 bits, máscara `0xFFFFFF`), aplica desplazamientos de bloques relativos y agrega banderas `*R`/`*SE` para registros `M`. |
| `BYTE C'...'` | `+len` | Convierte cada carácter a su representación ASCII hexadecimal de 2 dígitos. |
| `BYTE X'...'` | `+ceil(len/2)` | Valida dígitos hexadecimales; si la cantidad de dígitos es impar, antepone un `0` a la izquierda automáticamente. |
| `RESW <n>` | `+3 * n` | Reserva `n` palabras (acepta decimal, sufijo `H` o prefijo `0X`). Interrumpe el registro `T` actual. |
| `RESB <n>` | `+n` | Reserva `n` bytes (acepta decimal, sufijo `H` o prefijo `0X`). Interrumpe el registro `T` actual. |
| `BASE <simbolo>` | `0` | Establece `_baseAddress` con la dirección del símbolo en `TABSIM` para direccionamiento relativo a base (`b=1`). |
| `NOBASE` | `0` | Limpia `_baseAddress` (`null`), deshabilitando el direccionamiento relativo a base. |
| `EQU <expr>` | `0` | Requiere etiqueta. Evalúa la expresión y guarda el símbolo en `TABSIM` con su valor y tipo (`A` o `R`). Si hay error o mezcla de símbolos de diferentes bloques, registra el error y asigna `0xFFFF` como absoluto. |
| `ORG [expr]` | Variable | Con expresión: guarda el `LOCCTR` actual en una pila (`pilaORG`) y salta al valor evaluado. Sin operando: restaura el `LOCCTR` anterior desde `pilaORG` (reporta error si la pila está vacía). Interrumpe el registro `T`. |
| `USE [nombre]` | `0` | Cambia al bloque especificado (o a `DEFAULT` si se omite). Crea el bloque en `TABBLK` de la sección actual si no existe. |
| `CSECT` | `0` | Requiere etiqueta. Crea una nueva sección de control con sus propias tablas `TABSIM` y `TABBLK` (bloque `DEFAULT` en `0000`), reinicia el evaluador y limpia `_baseAddress`. |
| `EXTDEF id1, id2...` | `0` | Declara símbolos definidos en la sección actual que se exportan en registros `D`. |
| `EXTREF id1, id2...` | `0` | Registra símbolos externos en `TABSIM` con `Tipo = "E"`, `Direccion = 0`, `EsRelativo = false`, y los exporta en registros `R`. |

### Evaluador de expresiones

Implementado en [`EvaluadorExpresiones.cs`](ProyectoSoftwareSistemas/EvaluadorExpresiones.cs) como un analizador descendente recursivo (`ParseExpresion` → `ParseTermino` → `ParseFactor` → `EvaluarToken`):

- **Operadores soportados**: `+`, `-`, `*`, `/`, paréntesis `(...)` y signos unarios `+`/`-`.
- **Control algebraico de relatividad**:
  - Cada término lleva su conteo relativo (`RelCount`), un diccionario `BloquesRelativos` (bloque → coeficiente) y un diccionario `SimbolosExternos` (símbolo externo → coeficiente con signo).
  - Suma/resta: propaga valores, `RelCount`, bloques relativos y símbolos externos con el signo correspondiente.
  - Multiplicación/división: prohíbe operandos relativos (`RelCount != 0`) y símbolos externos; valida división entre cero.
  - Resultado final: solo se permite `RelCount` en `{-1, 0, 1}`. Un resultado con `RelCount == 1` es relativo (`R`); con `RelCount == 0` es absoluto (`A`).

### Estructura del programa objeto

Generado por [`GeneradorProgramaObjeto.cs`](ProyectoSoftwareSistemas/GeneradorProgramaObjeto.cs) para cada sección de control:

| Registro | Formato | Detalles de implementación |
| :---: | :--- | :--- |
| **`H`** | `H<Nombre(6)><DirIni(6X)><Longitud(6X)>` | Nombre ajustado a 6 caracteres (prioriza etiqueta de `START` en la sección principal). La longitud es `max(b.DirInicial + b.Longitud) - dirInicial`. |
| **`D`** | `D[<Simbolo(6)><Dir(6X)>]...` | Hasta 73 caracteres por registro (máximo 6 símbolos por línea). Direcciones ajustadas con `DirInicial` de su bloque. Intercalado con `R` respetando el orden del código fuente. |
| **`R`** | `R[<Simbolo(6)>]...` | Hasta 73 caracteres por registro (máximo 12 símbolos por línea). |
| **`T`** | `T<DirIni(6X)><Long(2X)><CodigoObjeto>` | Máximo 30 bytes (60 caracteres hexadecimales) por registro. Se cierra y abre nuevo registro ante cambio de bloque, `RESW`, `RESB`, `ORG` o desborde de 60 caracteres. |
| **`M`** | `M<Dir(6X)><MediosBytes(2D)><+/-><Simbolo(6)>` | Generado para instrucciones de **Formato 4** (`dirAbsoluta + 1`, `05` medios bytes) y directivas **`WORD`** (`dirAbsoluta`, `06` medios bytes). Se emiten primero los símbolos externos (`+`/`-`) y luego la relocalización relativa local (`+<NombreSeccion>`). |
| **`E`** | `E<DirEjecucion(6X)>` o `E` | La sección principal incluye la dirección de ejecución (símbolo de `END` o primera instrucción ejecutable); las secciones secundarias emiten `E` vacío. |

### Gestión de errores

El ensamblador captura y muestra errores en tres niveles sin detener bruscamente la generación del archivo intermedio:

1. **Errores léxicos y sintácticos (ANTLR4)**: Capturados por `LexerErrorListener` y `ParserErrorListener`, mostrados en un cuadro de diálogo resumen (primeros 10 errores con línea, columna y token).
2. **Errores de Pasada 1**: Símbolo duplicado, falta de registros o exceso de registros en Formato 2, número fuera de rango (`[0, 15]`) en `SHIFTL`/`SHIFTR`/`SVC`, sintaxis inválida en Formato 1 o `BYTE`, operandos inválidos en `RESB`/`RESW`, `EQU` sin etiqueta o con símbolos de distintos bloques, `ORG` sin valor previo, `CSECT` sin nombre, símbolo de `END` fuera de la sección principal.
3. **Errores de Pasada 2**: Símbolo no definido, símbolos externos en Formato 3 (requieren Formato 4 `+`), expresión no válida como dirección, constante o desplazamiento fuera de rango, dirección no relativa sin `BASE` configurada, división entre cero, paréntesis desbalanceados. Cuando ocurre un error en Formato 3/4 o `WORD`, se genera código de relleno de error (`...FFF`, `...FFFFF` o `FFFFFF`) y se registra el mensaje en la columna `Errores`.

---

## Cargador-Ligador de dos pasos

Implementado en [`CargadorLigador.cs`](ProyectoSoftwareSistemas/CargadorLigador.cs) y accesible desde el menú **Acciones → Cargar/Ligar (`F7`)**:

### Paso 1 (`Cargar`)
1. Solicita al usuario la dirección inicial de carga del sistema operativo (**`DIRPROG`**) en hexadecimal y asigna `DIRSC = DIRPROG` (bloquea el campo `txtDirProg` tras el primer archivo).
2. Permite cargar uno o varios módulos objeto (`.obj`) secuencialmente de forma **atómica** (si hay un error en un archivo, no corrompe la `TABSE` existente).
3. Procesa cada registro **`H`** (extrae nombre de sección y `LONSC`) y cada registro **`D`** (extrae símbolos definidos y calcula su dirección real `DIRSC + dirRelativa`), validando que no existan secciones ni símbolos externos duplicados.
4. Actualiza la tabla **TABSE** (`Sección Control`, `Símbolo`, `Dirección`, `Longitud`), incrementa `DIRSC += LONSC` y muestra el tamaño total acumulado en `Tamaño de programa` (`XXXXH`).

### Paso 2 (`Ligar`)
1. Reinicia `DIRSC = DIRPROG` y `DIREJ = DIRPROG` y recorre todos los módulos cargados en orden.
2. **Registros `T`**: Convierte cada par de caracteres hexadecimales a `byte` y los escribe en `memoriaFisica` en `DIRSC + dirT`.
3. **Registros `M`**: Busca el símbolo (o sección de control) en `TABSE`. Si no existe, lanza una excepción de símbolo externo indefinido. Si existe, aplica suma (`+`) o resta (`-`) sobre 3 bytes leídos con inicialización perezosa (`0xFF` si no fueron escritos):
   - **5 medios bytes (`05`)**: Preserva el nibble superior (`0xF00000`), modifica los 20 bits inferiores (`0x0FFFFF`) y marca como modificados el 2.º y 3.er byte.
   - **6 medios bytes (`06`)**: Modifica los 24 bits completos (`0xFFFFFF`) y marca como modificados los 3 bytes.
4. **Registros `E`**: Si especifica dirección de ejecución, actualiza `DIREJ = DIRSC + dirE`.
5. **Mapa de Memoria**: Dibuja bloques alineados a 16 bytes (`0` a `F`), omite regiones completamente vacías con `...`, rellena bytes no escritos en `FF` (gris oscuro) y resalta en **rojo negrita** los bytes alterados por registros `M`.

---

## Interfaz gráfica de escritorio (Windows Forms)

### Ventana principal (`InterfazSicXE`)
- **Menú Archivo**:
  - `Abrir` (`Ctrl+O`): Carga archivos `.asm` o `.txt`.
  - `Guardar` (`Ctrl+S`) / `Guardar como` (`Ctrl+G`): Guarda el código fuente actual.
  - `Nuevo` (`Ctrl+N`): Limpia editor y tablas con confirmación previa.
- **Menú Acciones**:
  - `Ensamblar` (`F5`): Ejecuta las 3 pasadas, actualiza las 4 tablas, genera los archivos `.obj` y exporta el archivo Excel (si el archivo fuente está guardado).
  - `Cargar/Ligar` (`F7`): Abre la ventana `CargadorLigador`.
- **Panel superior**: Editor de código (`RichTextBox`) con fuente `Consolas 12pt`, soporte de tabulaciones y sin ajuste de línea.
- **Panel inferior (cuadrícula 2×2)**:
  1. **Archivo Intermedio**: Coloreado dinámicamente por `NumeroBloque` y con filas `CSECT` resaltadas en azul claro y negrita.
  2. **TABSIM**: Muestra `Seccion`, `Simbolo`, `Direccion` (hex `X4`), `Tipo`, `NumBloq` y `SimboloExterno`, coloreado por sección.
  3. **Tabla de Bloques**: Muestra `Seccion`, `Numero`, `Nombre`, `Locctr`, `Inicio` y `Longitud` (en hex `X4`), coloreado por sección.
  4. **Programa Objeto**: Lista los registros `H/D/R/T/M/E` coloreados según la sección de control a la que pertenecen.

### Ventana Cargador-Ligador (`CargadorLigador`)
- Barra superior con campos **Dirección de carga** (`DIRPROG`), **Tamaño de programa** (`txtTamprog`) y botones **Cargar**, **Ligar** y **Limpiar**.
- Panel izquierdo dividido entre la lista de módulos `.obj` cargados y la tabla **TABSE**.
- Panel derecho con el **Mapa de Memoria** de 17 columnas (`Dir` + `0`..`F`).

---

## Archivos de salida generados

Al ensamblar un programa guardado, la aplicación genera automáticamente en el directorio de trabajo (`bin/Debug/` al ejecutar desde Visual Studio):

1. **Reporte Excel**: `output/<NombreArchivo>_ArchivoIntermedio.xlsx` (se abre automáticamente con la aplicación predeterminada del sistema), compuesto por:
   - `ArchivoIntermedio`: `Num. Linea`, `Num. Bloque`, `P.C.`, `Etiq.`, `CodOp`, `Op`, `Frmt. Inst`, `M.D.`, `Errores`, `C.O.`.
   - `ProgObj_<Modulo>`: Una hoja por cada sección de control con sus registros `H`, `D`, `R`, `T`, `M`, `E`.
   - `TABSIM_<Seccion>`: Símbolos, direcciones, tipos, bloques e indicador de símbolo externo.
   - `TABBLK_<Seccion>`: Bloques, longitudes y direcciones iniciales.
2. **Módulos Objeto**: `output/PO/<NombreSeccion>.obj`, un archivo de texto por cada sección de control listo para ser cargado directamente en `CargadorLigador`.

---

## Requisitos, instalación y ejecución

### Opción 1: Versión Web — Blazor WebAssembly (Multiplataforma)

#### Requisitos previos
- **SDK de .NET 10** (Windows, macOS o Linux).

#### Ejecución local
1. Clonar el repositorio:
   ```bash
   git clone https://github.com/victorhugoperezcruz/SICXE-Compiler.git
   cd SICXE-Compiler
   ```
2. Ejecutar el servidor de desarrollo de Blazor WebAssembly:
   ```bash
   dotnet run --project SicXe.Web/SicXe.Web.csproj
   ```
3. Abrir en el navegador la URL local mostrada en consola.

#### Compilación y despliegue en Cloudflare
El proyecto está conectado a **Cloudflare** mediante [`cloudflare-build.sh`](cloudflare-build.sh) y [`wrangler.jsonc`](wrangler.jsonc):

- **Build para producción** (genera los archivos estáticos en `./output/wwwroot`):
  ```bash
  bash cloudflare-build.sh
  ```
- **Despliegue manual con Wrangler** (opcional, si no se usa el despliegue automático desde Git):
  ```bash
  npx wrangler deploy
  ```

---

### Opción 2: Versión de Escritorio — Windows Forms (Windows)

#### Requisitos previos
- **Sistema Operativo**: Windows.
- **IDE**: Visual Studio 2017, 2019 o 2022 con la carga de trabajo *Desarrollo de escritorio de .NET*.
- **Framework**: `.NET Framework 4.7.2`.

#### Pasos para compilar y ejecutar
1. Abrir la solución [`ProyectoSoftwareSistemas/SICXE.sln`](ProyectoSoftwareSistemas/SICXE.sln) en Visual Studio.
2. Restaurar los paquetes NuGet si es necesario (los paquetes ya están referenciados en `packages.config`).
3. Compilar (`Ctrl+Shift+B`) y ejecutar (`F5`).
4. Para probar:
   - Abrir cualquiera de los archivos de ejemplo en `ProyectoSoftwareSistemas/bin/Debug/input/` mediante **Archivo → Abrir (`Ctrl+O`)**.
   - Presionar **`F5`** (o **Acciones → Ensamblar**).
   - Abrir **Acciones → Cargar/Ligar (`F7`)**, ingresar una dirección hexadecimal (por ejemplo `4000`), cargar los archivos `.obj` generados en `output/PO/` y presionar **Ligar**.

---

## Ejemplos incluidos

El repositorio incluye una batería de archivos de prueba en [`ProyectoSoftwareSistemas/bin/Debug/input/`](ProyectoSoftwareSistemas/bin/Debug/input/) que cubren instrucciones básicas, bloques de programa, expresiones aritméticas y secciones de control:

- **Bloques y expresiones**: `Bloq1.txt`, `Bloq2.txt`, `Bloq3.txt`, `EXPR1EXP.txt`, `EXPR2EXP.txt`, `EXPR3EXP.txt`.
- **Secciones de control**: `sec1.txt`, `sec2.asm`, `sec3.asm`.
- **Ejercicios generales y casos de error**: `COPY.asm`, `COPY_P8.asm`, `EJER1.TXT`, `EJER2.TXT`, `EJER3.txt`, `EJERCFINAL.txt`, `EXA2.txt`, `P1.txt`, `P2.txt`, `P3.txt`, `PAR4.asm`, `PRINCIPAL_CLASE.asm`, `PROG_CLASE.asm`, `prog_ok.asm`, `prog_err.asm`, `SUM_TAB2.TXT`, `TERCEREX.asm`.

### Ejemplo: Secciones de control (`sec1.txt`)

```asm
PROG    START   0
        EXTREF  NUM1,TABLE2,PROG1
        EXTDEF  COUNT,TABLE
FIRST   LDX     #0
        +LDB    #TABLE2
        BASE    TABLE
        +TIX    NUM1
        +STA    PROG1, X
        ADD     TABLE, X
COUNT   RESW    1
TABLE   RESB    4096
TOTAL   RESW    1
PROG1   CSECT
        EXTDEF  NUM1, TABLE2
        EXTREF  COUNT, TABLE
        LDB     #TABLE2
NUM1    RESW    1
TABLE2  RESB    4096
TOTAL   WORD    COUNT-TABLE+NUM1
        END     FIRST
```

### Ejemplo: Bloques de programa y expresiones (`Bloq1.txt`)

```asm
BLOQUES START   0
        STL     RETADR
CLOOP   JSUB    RDREC
        +COMP   #MAXLEN
FIRST   LDA     LENGTH
        USE     CDATA
RETADR  RESW    1
LENGTH  RESW    1
        USE     CBLKS
BUFFER  RESB    4096
NUM     EQU     18
BUFFEND EQU     *
MAXLEN  EQU     BUFFEND-BUFFER
RES     EQU     (MAXLEN*NUM-500H)/2
        USE
RDREC   CLEAR   X
        +LDT    #INIC
        USE     CDATA
INPUT   BYTE    X'F1'
        USE     INST
        CLEAR   X
INIC    LDA     #10
        USE     FINAL
FIN     RSUB
EXPRE   EQU     RETADR+BUFFEND-BUFFER
        USE
        LDT     LENGTH
        WORD    RETADR+BUFFEND-BUFFER+10
        WORD    MAXLEN+10
        END     INIC
```

---

## Dependencias

### Versión Web y Núcleo (`SicXe.Web` y `SicXe.Core` — .NET 10)

Declaradas en [`SicXe.Web/SicXe.Web.csproj`](SicXe.Web/SicXe.Web.csproj) y [`SicXe.Core/SicXe.Core.csproj`](SicXe.Core/SicXe.Core.csproj):

| Paquete | Versión | Uso |
| :--- | :---: | :--- |
| `Microsoft.AspNetCore.Components.WebAssembly` | `10.0.0` | Runtime de Blazor WebAssembly en el navegador |
| `Microsoft.AspNetCore.Components.WebAssembly.DevServer` | `10.0.0` | Servidor local de desarrollo para Blazor WebAssembly |
| `Antlr4.Runtime.Standard` | `4.13.1` | Runtime de ANTLR4 compatible con .NET moderno / WebAssembly |

### Versión de Escritorio (`ProyectoSoftwareSistemas` — .NET Framework 4.7.2)

Declaradas en [`ProyectoSoftwareSistemas/packages.config`](ProyectoSoftwareSistemas/packages.config):

| Paquete | Versión | Uso |
| :--- | :---: | :--- |
| `Antlr4` / `Antlr4.CodeGenerator` | `4.6.6` | Generación del lexer y parser C# a partir de `SICXE.g` |
| `Antlr4.Runtime` | `4.6.6` | Tiempo de ejecución de ANTLR4 |
| `ClosedXML` | `0.105.0` | Generación de libros de Excel (`.xlsx`) |
| `ClosedXML.Parser` | `2.0.0` | Dependencia de fórmulas de ClosedXML |
| `DocumentFormat.OpenXml` / `Framework` | `3.1.1` | Manipulación de documentos OpenXML |
| `ExcelNumberFormat` | `1.1.0` | Formato numérico en Excel |
| `RBush.Signed` | `4.0.0` | Dependencia de ClosedXML |
| `SixLabors.Fonts` | `1.0.0` | Cálculo de ajuste automático de columnas en Excel |
| `Microsoft.Bcl.HashCode`, `System.Buffers`, `System.Memory`, `System.Numerics.Vectors`, `System.Runtime.CompilerServices.Unsafe` | Varias | Dependencias base de .NET Standard 2.0 en .NET Framework 4.7.2 |
