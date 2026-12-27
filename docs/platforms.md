# Platform support

| Platform | Scaffold | Verification |
| --- | --- | --- |
| Backend | .NET 11, DDD layers | xUnit in an isolated Docker container |
| Web | React, TypeScript, Tailwind and shadcn-style components | Playwright in an isolated Docker container |
| iOS | SwiftUI and XcodeGen | XCTest and XCUITest on an iOS simulator in a disposable macOS VM |
| Android | Kotlin, Jetpack Compose and Gradle | JUnit and instrumented Compose tests on an emulator in a disposable VM |
| Gaming | Unreal Engine 5.9 C++ project | Automation Framework, with JSON reports in a disposable VM |
| 2D and 3D | Blender Python scene module | Python unittest inside background Blender in a disposable VM |

The generated starters provide minimal application code and smoke tests. AI-generated tests should reference the approved flow IDs and compile against the scaffold before the red stage. For missing types, use runtime checks or add interfaces to the scaffold. A build failure does not count as a failing assertion.

The Linux worker verifies .NET and React only. For native projects, use the [native worker](native-worker.md). A worker claims a job only when it supports every selected platform. Mixed projects run managed checks in Docker and native checks in separate disposable VMs. The Unreal profile uses `-NullRHI` and covers headless automation; rendering and device-specific tests need a separate GPU or physical-device environment.

Generated projects include screenshot capture through Playwright for web guides. Run `./scripts/guides.sh en` or `./scripts/guides.sh it` after installing project dependencies, Playwright Chromium and the Python requirements in guides/. Add flow-specific `*.guide.ts` tests and matching image references in guides/raw/. The guide command captures screenshots before rendering PDFs.
