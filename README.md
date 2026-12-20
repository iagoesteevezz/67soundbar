# 67soundbar

Set your Windows volume to **67** and see what happens.

![When the volume reaches 67, a kid pops up behind the volume bar, spins and turns into a monster wrapped in black smoke that bobs to the beat](docs/demo.gif)

🔊 [Watch the video with sound](docs/demo.mp4)

## Download

### [⬇ Download 67soundbar.exe](https://github.com/iagoesteevezz/67soundbar/releases/latest/download/67soundbar.exe)

1. Download the file, save it in a folder where it can stay (for example Documents) and open it.
   There is nothing to install.
2. If Windows shows **"Windows protected your PC"**, click **More info → Run anyway**.
   It appears because the app is not signed with a paid certificate. All the code is in this
   repository and, if you prefer, you can [build it yourself](#build).
3. Look for the purple **67** icon next to the clock (it may be hidden under the `^` arrow). If you open
   the app again while it is running, a notification reminds you that it is already there.
4. Turn the volume up or down to 67.

Made for Windows 11. It should work on Windows 10, but it has not been tested there.

## What it does

Windows changes the volume in steps of 2 and skips 67. While the app is running, the volume keys go
66 → **67** → 68 going up and 68 → **67** → 66 going down. Every other step stays the same.

Right-click the icon to open the menu:

- **Enabled**: pause or resume.
- **Start with Windows**: open the app automatically when the PC starts (if you move the `.exe`, tick it
  again).
- **Test**: play the sound and the animation without touching the volume.
- **Sound volume**: **Follow PC volume** (the default) plays the 67 sound as loud as everything else on
  your PC. **75%**, **50%**, **25%** or **10% of PC volume** make it quieter; 50% sounds half as loud.
  It can't be louder than the PC volume, because Windows applies that volume to every sound.
- **Animation size**: from **25%** to **150%** (25, 50, 75, Normal, 125, 150). The volume bar keeps its size.
- **Position**: **Above the bar** (the default), or **Left of the bar** / **Right of the bar**, where the
  characters come out of the taskbar instead.
- **Exit**: close the app.

Choosing a size or a position plays the animation, so you can see how it looks.

It does not connect to the internet or collect any data.

## Uninstall

Untick **Start with Windows**, click **Exit** and delete the `.exe` and the `%APPDATA%\67soundbar` folder.

## Build

Nothing to install: it uses the C# compiler that comes with Windows. Download the code and run this in its folder:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The app is written to `dist\67soundbar.exe`.

<details>
<summary>Regenerate the audio and the characters</summary>

`assets\67.wav` and `assets\sprites` are already generated. To extract them again from `assets\67video.mp4`,
with [uv](https://docs.astral.sh/uv/) installed:

```powershell
uv run tools/make-sprites.py
```

The animation timings (drop, beat, spin) are the constants at the top of `src\Overlay.cs`, and the smoke
is in `src\BlackWave.cs`.

</details>

## Credits

The music and images from the meme belong to their creators. This project is a fan-made joke and is not
affiliated with them.
