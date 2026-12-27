# Platform support

| Platform | Intended stack | Test tools | Current verification |
| --- | --- | --- | --- |
| Backend | .NET 11, ASP.NET Core, DDD | xUnit | Isolated Linux worker |
| Web | React, TypeScript, shadcn/ui | Playwright | Isolated Linux worker |
| iOS | Swift, SwiftUI | XCTest, XCUITest | Dedicated macOS runner planned |
| Android | Kotlin, Jetpack Compose | JUnit, Android instrumented tests | Emulator runner planned |
| Gaming | Unreal Engine 5.9 | Automation Framework, Gauntlet | Unreal host planned |
| 2D and 3D | Blender | Python unittest, background Blender | Blender runner planned |

Native profiles currently generate planning directories and documentation. They require platform-specific project templates and execution adapters before automated verification. Unreal requires an appropriate Epic license and installation. iOS requires Apple tooling and signing for device deployment.

The .NET and web runner uses preloaded packages. Tests must compile against the scaffold before the red stage. A compilation failure is an infrastructure error, and does not count as a failing assertion. For new .NET types, tests can initially check for the expected type through reflection. Review generated tests for meaningful behavior.

## Native verification on a trusted host

The repository includes `scripts/verify-native.py` for explicitly running the platform's installed tools. It runs project code on the selected host, so use a disposable, isolated machine for generated projects. It is not connected to the automatic Linux verification queue.

Examples from a trusted checkout

```bash
python3 scripts/verify-native.py ios ./ios-project --xcode-project App.xcodeproj --scheme App --destination 'platform=iOS Simulator,name=iPhone 16'
python3 scripts/verify-native.py android ./android-project
python3 scripts/verify-native.py unreal ./game --uproject Game.uproject --unreal-editor UnrealEditor-Cmd
python3 scripts/verify-native.py blender ./scene-project
```

For Blender, provide a `tests/blender/run_tests.py` script that runs Python unittest and exits nonzero on failure. Unreal tests should use Automation Framework and export a report. iOS UI flows use XCUITest, and Android device flows use instrumented tests.
