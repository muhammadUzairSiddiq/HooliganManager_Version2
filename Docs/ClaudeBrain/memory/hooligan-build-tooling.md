---
name: hooligan-build-tooling
description: How to compile-check Hooligan Manager scripts and run Blender without MCP on this machine
metadata:
  node_type: memory
  type: reference
  originSessionId: 179f4da1-acc0-4a56-b7e7-2a5f6d9f567b
  modified: 2026-12-22T16:21:55.355Z
---

- New PC (22 Dec): compiler is `Editor/Data/DotNetSdk/dotnet.exe` + `Editor/Data/DotNetSdk/sdk/10.0.303/Roslyn/bincore/csc.dll` (no NetCoreRuntime/DotNetSdkRoslyn folders). Unity 6000.7.1f1 at `C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor` (Hub is the Store app); the project was upgraded to it by the developer's choice. Compile rsp is now `Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp`. Git installed via winget. Blender/Mixamo tool folders from the old PC may not exist here; check before use.
- Old PC: Unity editor `C:\Users\User\Desktop\D drive Data\Unity Game Engine\6000.0.80f1\Editor` (Hub at `D:\Unity HUB`). Compile check without the editor: dotnet.exe + DotNetSdkRoslyn/csc.dll with `Library/Bee/artifacts/1300b0aE.dag/Assembly-CSharp.rsp` (see `Tools/Recovery/compile_recovery.py`; no system Python installed).
- Blender: USE the portable build `D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe` (downloaded 11 Dec, checksum verified, runs headless with -b). The Store app (5.3.1) still says "Access is denied" from scripts. Older fallback: Unity editor mesh builders (Assets/Scripts/Editor/Police/PoliceArtBuilder.cs).
- Editor command bridges (files in `.utmp/*-command.txt` polled from EditorApplication.update) are NOT read while the editor idles. Wake it by sending Ctrl+R to the Unity window (SetForegroundWindow + keybd_event), which also refreshes and recompiles. No python or node in Git Bash, so edit with sed or the Edit tool.
Related: [[hooligan-project-bible]]
