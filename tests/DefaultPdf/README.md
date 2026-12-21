# PS-012 — Android PDF association, stage 1

No Android API permits an ordinary installer to silently replace a user's PDF handler. The app uses ordinary `ACTION_VIEW` with `CATEGORY_DEFAULT`, `application/pdf`, and a temporary read grant for one synthetic `content://` PDF. It does not force the Android share chooser, set a preferred activity, clear preferences, request a role, or report a default was set. Settings links are ordinary app settings and system settings fallback, not app-specific deep links with assumed OEM behavior.

## Release-source audit (21 December 2026)

| Application | Examined release | Result |
|---|---|---|
| PDF Reader | [v0.11.11](https://github.com/jkusa87-art/PDF-Reader-by-Paker/blob/v0.11.11/PakerReaderAndroid/MainActivity.cs) | VIEW+DEFAULT, `application/pdf`, content/file; handles VIEW data URI in `OnNewIntent`/startup and serves the PDF via content resolver. Stage 1 eligible. |
| PDF Editor | [v0.20.12](https://github.com/jkusa87-art/PDF-Editor-by-Paker/blob/v0.20.12/PakerEditorAndroid/MainActivity.cs) | VIEW+DEFAULT, `application/pdf`, content/file, handles VIEW URI. Stage 1 eligible. Image SEND does not imply image VIEW. |
| Paker archive manager | [v1.8.19](https://github.com/jkusa87-art/Paker/blob/v1.8.19/PakerAndroid/MainActivity.cs) | Archive VIEW/DEFAULT for ZIP, RAR aliases, more; future stage needs genuine test fixtures per MIME and an audit of broad `application/octet-stream`. Do not prompt for generic binary files. |
| Photo | [v2.0.1](https://github.com/jkusa87-art/Photo-by-Paker/blob/v2.0.1/android/app/src/main/AndroidManifest.xml) | VIEW/DEFAULT `image/*`, content/file; future stage must test the actual supported formats, not assume all images. |
| Office | [v0.65.31](https://github.com/jkusa87-art/Office-by-Paker/tree/v0.65.31) | No native AndroidManifest in reviewed tag tree; APK-based audit needed before enabling. |
| Video | [v2.0.2](https://github.com/jkusa87-art/Video-by-Paker/blob/v2.0.2/android/app/src/main/AndroidManifest.xml) | VIEW OAuth callback only, no local media VIEW filter. |
| Audio Discs | [v1.7.1](https://github.com/jkusa87-art/Audio-Discs-by-Paker/blob/v1.7.1/android/app/src/main/AndroidManifest.xml) | No local audio VIEW filter. |
| Books | [v0.1.3](https://github.com/jkusa87-art/Books-by-Paker/blob/v0.1.3/android/app/src/main/AndroidManifest.xml) | Launcher only, no file VIEW filter. |
| Notepad | [v0.1.3](https://github.com/jkusa87-art/Notepad-by-Paker/blob/v0.1.3/android/app/src/main/AndroidManifest.xml) | Launcher only, no file VIEW filter. |

Only the two review-confirmed PDF packages appear in the stage-1 allowlist, and even they must match an installed `ACTION_VIEW` filter at runtime. Existing launcher package visibility suffices for these applications. No new permission or package visibility declaration. No changes to any handler app, signing, release workflows, version, or beta channel. No production artifact is published.

## Test gates

Workflow `PS-012 Android PDF defaults` builds an unsigned-for-production Manager Debug APK, verifies the published tagged Reader APK by SHA-256/signature/package, builds a disposable competitor and exercises the real API 35 resolver on a hosted AOSP API 35 emulator. The first run's Google APIs image stopped at a system Pixel Launcher ANR before the Manager search control appeared; the neutral AOSP image and direct MAIN/LAUNCHER start avoid depending on that launcher, without changing any association assertion. The competitor independently reads the sample and checks a content URI, read grant, and lack of write grant. Test harness uses ADB only to install disposable emulator fixtures and tap normal UI; no preferred-app state changes through shell or device-owner setup. Three clean API 35 emulators isolate Reader Just once, competing Always + genuine Manager update, and fresh install cancel/retry. The previous single-emulator sequence showed the competitor launched once by alternative choice while Always remained tied to the last-used Reader, so it did not prove a default. A fresh resolver is mandatory for each association assertion. The actual Manager install/update scenarios consent through Android Settings' normal unknown-app-source UI and Package Installer confirmation, not adb appops or forced install for the subject Reader. In the update scenario the older signed v0.11.10 fixture is pinned by digest and must be replaced with a higher version code by Manager. No test claim is made until hosted CI passes.

Before merging/release, also test the end-to-end Manager install callback and verify the hosted run (a PR/check is not evidence that the gate passed). On emulator or phone:

1. Start clean with a competing PDF handler; install PDF Reader using Manager's explicit installation flow. Cancel the system installer once: no default dialog. Retry/consent: after Android confirms success, optional dialog appears; select Later; no preference changes. Search Reader card: Set as default is still available.
2. Open the sample, cancel native chooser, return to Manager; no application should be set by Manager. Repeat, choose Reader/Just once; verify rendered text `Paker PDF example`. Repeat with Always if offered; verify a subsequent ordinary VIEW opens the same recipient. A skipped dialog, back, or single-handler auto-launch does not prove a default was set.
3. Set a competing viewer as default through Android UI; confirm Manager's sample opens it, then use Settings and follow the instructions only if you want to change the association. If OEM does not support clearing/changing through those menus, report the limitation, not success.
4. Install an update to an already installed reader via Manager. No automatic association dialog and no preference replacement. Repeat with failed install, absent/unavailable target, Editor, and pack/batch flows (the card action is available after install; no surprise dialog in batch).
5. Check on API 26/30/35 and actual manufacturer settings, 14 supported languages, large font/orientation, process re-creation while Android installer is open. If Manager process dies before the success callback, no forced dialog; persistent app action remains. Confirm no privileged permissions, no broad URI grant, no private document sharing, no production signing/release.

Further phases: archive ZIP/RAR, exact tested Office document and image types, audio/video only when local VIEW and URI read support exists. Any browser role must use official RoleManager only if the program itself qualifies. Do not treat this PDF pilot as closing the whole PS-012 issue.
