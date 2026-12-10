# Afterglow

Afterglow is a video screen saver for Windows 10 and 11. Pick a local video, open a Wallpaper Engine video project, or leave the built-in *Violet hour* landscape running. Each monitor gets a fullscreen view. Move the mouse or press a key to dismiss it.

## Install

1. Download the Windows ZIP from [Releases](https://github.com/gracefuligt0/animated-lockscreen-enabler/releases/latest).
2. Extract it to a folder you plan to keep. Right-click `Afterglow.scr` and select **Install**. On Windows 11, this command may be under **Show more options**.
3. In **Screen Saver Settings**, select **Settings** to choose a source. Use **Fullscreen** to try it, then **Save settings**.
4. Set the idle time in Windows and choose **Apply**. To require sign-in after the saver runs, select **On resume, display logon screen**, subject to your organization's policy.

Afterglow runs in the screen saver session. Windows owns the lock screen, credentials and sign-in policy. The app writes only its playback preferences to `%LOCALAPPDATA%\Afterglow\settings.json`.

## Video sources

For a Wallpaper Engine **Video** wallpaper, use **Open in Explorer** in Wallpaper Engine. In Afterglow, choose the project's `project.json` or its video file. Keep the original files in place. Scene, Web and Application wallpapers use different renderers and are unsupported.

H.264 MP4 is a good starting point. M4V, MOV, AVI and WMV playback depends on the Windows codecs installed. If a file moves or decoding fails, the saver falls back to *Violet hour*. Open Settings to see the problem or choose another file.

Videos fill the screen by default. **Fit entire video** keeps all edges visible and adds bars where needed. Audio starts muted. When enabled, it plays once on the primary monitor. The settings and Control Panel previews are always silent.

## Build and test

Use Windows PowerShell or PowerShell 7 on Windows with .NET Framework 4.8 installed. The build uses the framework's C# compiler and WPF assemblies. It needs no package restore.

```powershell
.\build.ps1 -Test -Package
```

The `build` folder contains the screen saver, a release ZIP and its SHA-256 checksum. Tests cover command-line modes, project resolution, preference storage, loading the settings window, and the Control Panel preview lifecycle. On an interactive Windows desktop, run `.\build.ps1 -MediaTest` to decode the included one-second H.264 clip, exercise two loops and briefly check fullscreen dismissal.

GitHub Actions builds and tests pushes and pull requests. A successful build on `main` publishes a release when the version in `VERSION` has no release yet.

## Remove

Choose another saver or **(None)** in Screen Saver Settings and apply the change. Delete the extracted folder. To remove your saved preferences too, delete `%LOCALAPPDATA%\Afterglow`.
