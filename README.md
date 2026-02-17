# MQTT CLI

A small, cross-platform MQTT command-line client for **subscribing** and **publishing**. Built with .NET 9 and [MQTTnet](https://github.com/dotnet/MQTTnet). Runs on **Windows** and **macOS** (and other .NET 9–supported platforms).

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

## Features

- **`sub`** – Subscribe to a topic and print messages to stdout
- **`pub`** – Publish a single message to a topic
- Optional **username/password** authentication
- Optional **TLS** with **`--ignore-cert`** for self-signed or dev certificates
- Clear errors when TLS/certificate validation fails
- Single executable, no runtime install needed when published self-contained

## Requirements

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

## Build & Run

```bash
# Build
dotnet build

# Run (from repo root)
dotnet run -- <command> [options]
```

### Publish a single executable

```bash
# macOS (e.g. arm64)
dotnet publish -c Release -r osx-arm64 --self-contained

# Windows (x64)
dotnet publish -c Release -r win-x64 --self-contained

# Output: bin/Release/net9.0/osx-arm64/publish/mqtt-cli
```

Then run: `./mqtt-cli` (or `mqtt-cli.exe` on Windows).

---

## Subscribe (`sub`)

Subscribe to a topic and print each message as `topic: payload`.

| Option        | Required | Default | Description                          |
|---------------|----------|---------|--------------------------------------|
| `--host`      | Yes      | —       | Broker hostname or IP                |
| `--port`      | No       | 1883    | Broker port                          |
| `--topic`     | Yes      | —       | Topic to subscribe to                |
| `--username`  | No       | —       | Username                             |
| `--password`  | No       | —       | Password                              |
| `--ignore-cert` | No     | false   | Skip TLS certificate verification    |

**Examples**

```bash
# Local broker, no auth
dotnet run -- sub --host localhost --topic "sensors/temperature"

# With auth and TLS (e.g. port 8883)
dotnet run -- sub --host broker.example.com --port 8883 --topic "alerts" --username user --password secret

# Self-signed or dev cert
dotnet run -- sub --host 10.1.5.140 --topic "test" --username editor --password mypass --ignore-cert
```

Subscriber runs until you stop it (e.g. Ctrl+C).

---

## Publish (`pub`)

Publish one message to a topic and exit.

| Option        | Required | Default | Description                          |
|---------------|----------|---------|--------------------------------------|
| `--host`      | Yes      | —       | Broker hostname or IP                |
| `--port`      | No       | 1883    | Broker port                          |
| `--topic`     | Yes      | —       | Topic to publish to                  |
| `--message`   | Yes      | —       | Message payload                      |
| `--username`  | No       | —       | Username                             |
| `--password`  | No       | —       | Password                              |
| `--ignore-cert` | No     | false   | Skip TLS certificate verification    |

**Examples**

```bash
# Local broker
dotnet run -- pub --host localhost --topic "sensors/temperature" --message "22.5"

# With auth
dotnet run -- pub --host broker.example.com --port 8883 --topic "alerts" --message "Hello" --username user --password secret --ignore-cert
```

---

## TLS and certificate validation

- **Port 1883** – plain TCP (no TLS).
- **Port 8883 (or 443)** – TLS. The broker’s certificate is validated by default. If validation fails (e.g. self-signed or hostname mismatch), the CLI prints a short error and suggests using **`--ignore-cert`** for development only.

**Security:** Use `--ignore-cert` only in dev or trusted environments. In production, use valid certificates and do not disable verification.

---

## Help

```bash
dotnet run -- --help
dotnet run -- sub --help
dotnet run -- pub --help
```

---

## License

MIT. See [LICENSE](LICENSE).
