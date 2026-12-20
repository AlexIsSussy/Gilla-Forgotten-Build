# Gilla PSX Retro Rendering

This change adds a lightweight URP 17 full-screen retro pass for Gilla's Unity 6 project.

## What it does
- Applies to the complete rendered game image, including environments, monsters, players, effects and UI rendered by the camera.
- Reduces the effective screen resolution for chunky PS1-era pixels.
- Quantizes color and adds a subtle ordered dither and scanline treatment.
- Uses URP RenderGraph blitting and XR texture sampling so the effect can run on Quest single-pass stereo.
- Keeps the effect on the renderer rather than replacing individual materials.

## Installation
The editor build hook creates `Assets/MonoBehaviour/Gilla_PSXRetroFeature.asset` and adds it to both `Mobile_Renderer.asset` and `PC_Renderer.asset` before a Unity build. In the Unity Editor, it can also be installed manually from **Gilla > Visuals > Install PSX Retro Effect**.

## Tuning
The default values are intentionally restrained for Quest performance and readability:
- Pixel scale: 2
- Color levels: 24
- Dither strength: 0.16
- Scanline strength: 0.025

The original dsoft20 shader collection targets Unity's Built-in Render Pipeline. This implementation adapts the full-screen retro treatment to Gilla's URP 17 renderer instead of importing Built-in-only shaders that could turn URP materials pink. It does not globally vertex-snap every mesh; that requires converting individual material shaders and is deliberately kept separate to avoid breaking Gilla's existing materials.
