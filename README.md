# TrayBatt

**Monitor de batería ligero y nativo para dispositivos inalámbricos en Windows 10 y Windows 11.**

TrayBatt muestra el porcentaje de batería de tus periféricos inalámbricos (ratones, auriculares, teclados y mandos) directamente en tu barra de tareas, sin necesidad de tener abiertos programas pesados en segundo plano como Logitech G HUB, Razer Synapse o Corsair iCUE.

---

## ✨ Características principales

- **Directo en tu barra de tareas (Multipantalla):**
  - Muestra iconos minimalistas junto al porcentaje de cada dispositivo en **todas tus pantallas conectadas**, ubicado por defecto a la izquierda del todo de cada barra de tareas.
  - **Sin bordes ni recuadros:** fondo transparente que se integra con tu barra de tareas.
  - **Arrastrable:** mantén pulsado el clic izquierdo sobre la barra para moverla a donde quieras (su posición se guarda automáticamente). Si quieres devolverla a la izquierda, haz clic derecho → **Snap Taskbar Bars to Left**.
- **Ocultación inteligente en pantalla completa:**
  - Detecta automáticamente cuando abres un juego (pantalla completa o sin bordes) o un vídeo en pantalla completa y oculta la barra **únicamente en ese monitor** para no estorbar. Al salir de pantalla completa, vuelve a aparecer sola.
- **Reajuste automático de monitores:**
  - Si conectas/desconectas una pantalla o cambias la resolución o escala de Windows, TrayBatt reposiciona automáticamente las barras en cada monitor.
- **Código de colores instantáneo:**
  - **Verde:** `50%` o más.
  - **Naranja:** entre `20%` y `49%`.
  - **Rojo:** por debajo de `20%`.
  - **Azul cielo (`⚡`):** dispositivo cargando.
- **Panel flotante (Flyout):**
  - Haz clic izquierdo en la barra de tareas o en el icono de la bandeja del sistema para ver todos tus dispositivos, su origen de detección y su barra de progreso.
  - Marca la estrella **`★`** en cualquier dispositivo para fijarlo en el icono de la bandeja del sistema.
- **Alertas de batería baja:**
  - Recibe una notificación de Windows cuando algún dispositivo baje del umbral que elijas (`10%`, `15%`, `20%` o `30%`), con un margen de 30 minutos entre avisos para no molestar.
- **Totalmente configurable:**
  - Intervalo de actualización en minutos (`1`, `2`, `5`, `10`, `15`, `30`, `45` o `60` minutos) más botón de refresco manual inmediato.
  - Opción para iniciar automáticamente con Windows.
  - Opción para mostrar u ocultar el widget de la barra de tareas.
- **Ultraligero y privado:**
  - Un único ejecutable nativo (sin instaladores, sin telemetría, sin conexión a internet y con consumo mínimo de RAM).

---

## 🎮 Dispositivos compatibles

TrayBatt lee la batería directamente mediante las APIs nativas de Windows y protocolos HID:

| Tecnología / Marca | Dispositivos soportados |
| :--- | :--- |
| **Logitech (HID++ 2.0)** | Ratones, teclados y auriculares inalámbricos por receptor **Lightspeed**, **Unifying**, **Bolt** o cable (ej. *PRO X Superlight*, *PRO X Wireless Gaming Headset*, *G733*, *G305*, *MX Master*, etc.). |
| **Sony PlayStation (HID)** | Mandos **DualSense (PS5)**, **DualSense Edge** y **DualShock 4 (PS4)**, incluyendo estado de carga. |
| **Microsoft Xbox (XInput)** | Hasta 4 mandos inalámbricos **Xbox 360 / One / Series**. |
| **Bluetooth / BLE (Windows PnP)** | Auriculares, ratones, teclados y accesorios Bluetooth estándar que reporten su batería a Windows. |

---

## 🚀 Instalación y uso

### Opción recomendada (Ejecutable listo para usar)
1. Descarga `TrayBatt.exe` desde la sección **Releases** (o desde la carpeta `dist/`).
2. Haz doble clic en `TrayBatt.exe` — **no requiere instalación ni descargas adicionales**.
3. Al abrirlo:
   - Verás los iconos y porcentajes en la parte izquierda de tu barra de tareas.
   - Haz **clic izquierdo** sobre la barra (o sobre el icono en la bandeja del sistema junto al reloj) para abrir el panel completo.
   - Pulsa el icono **`⚙`** para configurar el intervalo de actualización, el umbral de aviso de batería baja y el inicio automático con Windows.
   - Haz **clic derecho** sobre la barra o el icono de la bandeja para acceder al menú rápido:
     - **Open TrayBatt:** abre el panel.
     - **Snap Taskbar Bars to Left:** devuelve las barras a la esquina izquierda de cada monitor.
     - **Refresh Now:** fuerza una lectura inmediata.
     - **Exit:** cierra la aplicación.

> **Dónde se guarda tu configuración:**  
> Tus ajustes y la posición de la barra se guardan localmente en `%LocalAppData%\TrayBatt\settings.ini`.

---

## 🛠️ Compilar desde el código fuente

No necesitas Visual Studio ni instalar SDKs externos: TrayBatt se compila con el compilador de C# (`csc.exe`) que ya viene incluido en Windows 10 y Windows 11.

1. Clona o descarga este repositorio.
2. Ejecuta **`build.bat`** desde la raíz del proyecto.
3. El ejecutable final se generará en `dist\TrayBatt.exe` con el icono `assets\TrayBatt.ico` embebido.

---

## 📁 Estructura del proyecto

```text
TrayBatt/
├── assets/
│   ├── TrayBatt.ico          # Icono multi-resolución de la aplicación
│   └── TrayBatt.svg          # Vector original del icono
├── src/
│   ├── Models/
│   │   └── DeviceBatteryInfo.cs
│   ├── Providers/
│   │   ├── IBatteryProvider.cs
│   │   ├── HidBatteryProvider.cs     # Logitech HID++ 2.0 y Sony DualSense/DS4
│   │   ├── PnpBatteryProvider.cs     # Bluetooth / BLE nativo de Windows
│   │   └── XInputBatteryProvider.cs  # Mandos Xbox
│   ├── Services/
│   │   ├── BatteryMonitorService.cs  # Agregación, caché y alertas
│   │   └── SettingsService.cs        # Configuración local e inicio con Windows
│   ├── UI/
│   │   ├── DeviceGlyphRenderer.cs    # Iconos vectoriales minimalistas
│   │   ├── FlyoutForm.cs             # Panel flotante y ajustes
│   │   ├── TaskbarBarForm.cs         # Barra multipantalla y detección fullscreen
│   │   └── TrayIconRenderer.cs       # Icono dinámico de la bandeja del sistema
│   └── Program.cs                    # Punto de entrada, instancia única y eventos de pantalla
├── build.bat                         # Script de compilación en 1 clic
└── README.md
```
