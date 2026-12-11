# Afterglow

Afterglow Sync prepares a looping video from your current Wallpaper Engine wallpaper. On Windows 11, the separate Windhawk **Lock Screen Live Wallpaper** mod can play that video behind the clock when you press **Win+L**.

## Set up automatic loops

1. Download the [Windows ZIP](https://github.com/gracefuligt0/animated-lockscreen-enabler/releases/latest). Extract it to a writable folder you plan to keep.
2. Open `AfterglowSync.exe` while Wallpaper Engine is running. If prompted, select **Locate Wallpaper Engine** and choose its executable.
3. Wait for **Ready**, then choose **Copy folder path**. Use that folder as the video source in an already configured Lock Screen Live Wallpaper installation. It contains a single file, `Current.mp4`.
4. Select **Start with Windows** to resume syncing at sign-in. Closing the window keeps Sync running in the notification area. Double-click its icon to reopen it, or right-click to quit.

Afterglow watches the first display in Wallpaper Engine's saved configuration every two seconds. When you switch wallpapers, it prepares a new movie and checks that your selection is still current before replacing the previous loop. Locking while a recording is in progress uses the previous complete video. Use **Sync again** after editing a wallpaper's effects.

- MP4 and M4V wallpapers use the original video. Scenes with a single supported MP4 texture use that background directly. Effects layered over the video, such as a clock, are omitted.
- Other Scene and Web wallpapers and supported video formats use a 15-second silent recording of a dedicated Wallpaper Engine window. The scene is rendered at the primary display size. Recording takes a few extra seconds for loading and encoding. The loop can have a visible cut when it repeats.
- Application wallpapers and presets without a usable project are unsupported. If the renderer stops producing frames, Sync keeps the last working loop. Playlist changes are detected when Wallpaper Engine updates the selected file in its configuration.

Sync writes the loop and its selection information beside the executable. It never records the desktop. Windhawk handles playback on the actual lock screen and runs inside the Windows sign-in process. Afterglow runs as your desktop user and has no access to your login credentials. The mod is a separate dependency.

## Optional screen saver for Windows 10 and 11

The included `Afterglow.scr` plays a local video, a Wallpaper Engine Video project or the built-in *Violet hour* landscape after an idle timeout. Move the mouse or press a key to dismiss it.

1. Right-click `Afterglow.scr` and select **Install**. On Windows 11, this command may be under **Show more options**.
2. In **Screen Saver Settings**, select **Settings** and choose a video or the generated `Loops\Current.mp4`. Use **Fullscreen** to try it, then **Save settings**.
3. Set the idle time in Windows and choose **Apply**. To require sign-in after the saver runs, select **On resume, display logon screen**, subject to your organization's policy.

The screen saver stores its playback preferences in `%LOCALAPPDATA%\Afterglow\settings.json`.

H.264 MP4 is a good starting point. M4V, MOV, AVI and WMV playback depends on the Windows codecs installed. If a file moves or decoding fails, the saver falls back to *Violet hour*. Open Settings to see the problem or choose another file.

Videos fill the screen by default. **Fit entire video** keeps all edges visible and adds bars where needed. Audio starts muted. When enabled, it plays once on the primary monitor. The settings and Control Panel previews are always silent.

## Build and test

Use Windows PowerShell or PowerShell 7 on Windows with .NET Framework 4.8 installed. The build uses the framework's C# compiler and WPF assemblies. It needs no package restore.

```powershell
.\build.ps1 -Test -Package
```

The `build` folder contains both programs, a release ZIP and its SHA-256 checksum. Tests cover source selection, interrupted updates, settings and the Control Panel preview lifecycle. On an interactive Windows desktop, run `.\build.ps1 -MediaTest` to exercise H.264 decoding, looping, fullscreen dismissal and recording an animated test window.

GitHub Actions builds and tests pushes and pull requests. A successful build on `main` publishes a release when the version in `VERSION` has no release yet.

## Remove

Clear **Start with Windows**, quit Sync from its tray menu and choose another video source in your lock-screen player. If you installed the screen saver, choose another saver or **(None)** in Screen Saver Settings. Delete the extracted folder and any saved screen saver preferences in `%LOCALAPPDATA%\Afterglow`.
