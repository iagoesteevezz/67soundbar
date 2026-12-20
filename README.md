# 67soundbar

Pon el volumen de tu Windows al **67** y verás.

![Al llegar el volumen a 67, un niño sale de detrás de la barra de volumen, gira y se convierte en un monstruo envuelto en humo negro que se mueve al ritmo](docs/demo.gif)

🔊 [Ver el vídeo con sonido](docs/demo.mp4)

## Descargar

### [⬇ Descargar 67soundbar.exe](https://github.com/iagoesteevezz/67soundbar/releases/latest/download/67soundbar.exe)

1. Descarga el archivo y ábrelo. No hay que instalar nada.
2. Si Windows muestra **"Windows protegió su PC"**, pulsa **Más información → Ejecutar de todas formas**.
   Sale porque el programa no está firmado con un certificado de pago. El código está entero en este
   repositorio y, si lo prefieres, puedes [compilarlo tú](#compilar).
3. Busca el icono morado **67** junto al reloj (puede estar dentro de la flechita `^`).
4. Sube o baja el volumen hasta 67.

Hecho para Windows 11. En Windows 10 debería funcionar, pero no está probado.

## Qué hace

Windows mueve el volumen de 2 en 2 y se salta el 67. Con la app abierta, las teclas de volumen hacen
66 → **67** → 68 al subir y 68 → **67** → 66 al bajar. El resto de pasos no cambia.

Con clic derecho en el icono puedes:

- **Activado**: pausar o reanudar.
- **Iniciar con Windows**: que se abra sola al encender el PC (si mueves el `.exe`, vuelve a marcarlo).
- **Probar**: lanzar el sonido y la animación sin tocar el volumen.
- **Cambiar sonido...**: usar tu propio mp3, wav, m4a o wma. La animación seguirá el ritmo del original.
- **Usar sonido original**: volver al incluido.
- **Salir**: cerrar la app.

No se conecta a internet ni recoge datos.

## Desinstalar

Desmarca **Iniciar con Windows**, pulsa **Salir** y borra el `.exe` y la carpeta `%APPDATA%\67soundbar`.

## Compilar

No hace falta instalar nada: usa el compilador de C# que trae Windows. Descarga el código y ejecuta en su carpeta:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

El programa aparece en `dist\67soundbar.exe`.

<details>
<summary>Regenerar el audio y los personajes</summary>

`assets\67.wav` y `assets\sprites` ya están generados. Para volver a sacarlos de `assets\67video.mp4`,
con [uv](https://docs.astral.sh/uv/) instalado:

```powershell
uv run tools/make-sprites.py
```

Los tiempos de la animación (drop, ritmo, giro) son las constantes del principio de `src\Overlay.cs`, y el
humo está en `src\BlackWave.cs`.

</details>

## Créditos

La música y las imágenes del meme pertenecen a sus autores. Este proyecto es un chiste hecho por un fan y no
tiene relación con ellos.
