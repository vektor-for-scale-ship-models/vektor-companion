# Vektor Companion

Vektor Companion helps you set up scale model ships running Vektor firmware at the workbench and monitor live readings on the water.

![Vektor Companion dashboard showing live vessel telemetry](docs/assets/images/live-dashboard.png)

## Features

- Visual routing for radio inputs, control functions, and physical outputs.
- Setup for azipods, Voith Schneider drives, and tunnel thrusters, plus timed sequences for details like servo-operated hatches.
- Live telemetry, MAVLink inspection, and status monitoring for heading hold and dynamic positioning.

## Documentation

The documentation covers the first controller connection, model boat setup, and the app’s screens. [Vektor Companion documentation](https://vektor-for-scale-ship-models.github.io/vektor-companion/)

## Run from source

The desktop app runs on Windows, macOS, and Linux. The repo also includes Android and browser hosts. Running the desktop app from the repository root requires a .NET SDK that supports `net8.0`.

```sh
dotnet run --project Vektor.Desktop
```

## Contributing

Contributions are welcome! AI’s role is pair programming. It can help explore ideas, work through code, and review changes alongside a contributor. Project management and decisions about what to build stay with people. A prompt can start the work. The contributor reviews and understands the resulting changes before making the commit themselves.

Keep each commit focused on a single feature or fix and limited to two or three changed files at most. Smaller commits make reviews easier for everyone. :)

## License

[GNU Affero General Public License v3.0](LICENSE)

