# Native verification worker

The native worker runs generated projects in a fresh Tart VM for each selected native platform and job. It uses host-only networking, pinned SSH host keys and no host directory mounts. The worker sends the project archive and trusted harness over SSH, collects a bounded JSON result and deletes the clone. The VM template must contain all tools and dependencies before the job starts. The guest has no internet access.

## Prepare a dedicated host

Use an Apple Silicon Mac with Tart, Python 3 and OpenSSH installed. If projects also select .NET or React, install Docker and enable the managed profile. The Docker runner image is built by the start script. Use a dedicated machine with no production credentials. Review Tart's host-only networking and restrict host services reachable from guest networks with the host firewall.

Create a separate local Tart template for each platform. In each template enable SSH for a non-admin `factory` user, install the host's public key in that user's authorized_keys, and pin the template's SSH host public key in a host-side known_hosts file under the configured hostKeyAlias. Protect the private identity file on the host. Do not copy private keys, cloud credentials, signing identities or production data into the template. The SSH host key is retained by clones, so use a separate template and alias per trust domain.

| Profile | Required guest setup |
| --- | --- |
| ios | Xcode with a bootable simulator, command line tools, XcodeGen and Python 3. Set destination to an installed simulator. |
| android | Java, Gradle 8.11.1, Android SDK 35, cached Gradle dependencies, adb and a bootable AVD. Configure virtualization or software acceleration appropriate to the guest. |
| unreal | Licensed Unreal Engine 5.9 installation, compatible compiler and SDK. Set absolute build and editor executable paths and the target platform. |
| blender | Blender with its background Python API and Python 3. Set the Blender executable path. |

Prewarm and verify each template offline. Xcode licenses, simulator runtimes, Android SDK licenses, Gradle caches and Unreal installation are operator responsibilities. Android emulation inside a VM requires a supported acceleration configuration and may be slow or unavailable on some hosts. Unreal headless mode does not validate GPU rendering.

## Run

Copy `scripts/native-runner.example.json` to a private configuration file and replace the example paths, template names and simulator destination. Set `managed` to false if this worker should only handle native-only projects. Remove profiles that are not installed. Set `FACTORY_NATIVE_CONFIG` to that file, `FACTORY_URL` to the API's HTTPS address or loopback address, and `FACTORY_RUNNER_TOKEN` to the distinct runner token.

```bash
./scripts/start-native-runner.sh
```

The Linux worker and native worker may run simultaneously. Jobs are leased for five hours. A failed assertion can trigger an AI repair. Tool startup, compilation, missing reports and infrastructure errors stop automatic repair so an operator can fix the worker and queue verification again.

## Recovery

A process crash can leave a `factory-<uuid>` clone on the host. Inspect `tart list` and stop and delete only confirmed orphan clones with `tart stop NAME` and `tart delete NAME`. A lease expires automatically if a worker cannot report completion. A worker token can submit verification evidence, so restrict access to it.

## References

- [Tart quick start](https://tart.run/quick-start/)
- [Apple test results](https://developer.apple.com/documentation/xcode/running-tests-and-interpreting-results)
- [Unreal automation tests](https://dev.epicgames.com/documentation/en-us/unreal-engine/run-automation-tests-in-unreal-engine)
