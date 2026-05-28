# SyncWatch-SFTP

`SyncWatch-SFTP` is a WPF desktop application for monitoring local folders and uploading changed files to a remote Linux or FreeBSD server over SSH/SFTP.

It supports multiple sync tasks, password or private-key authentication, ignore rules, debounced file watching, and live activity logging.

## Features

- Monitor multiple local folders at the same time
- Upload `Created`, `Changed`, and `Renamed` files through SFTP
- Debounce duplicate `FileSystemWatcher` events before upload
- Ignore files by wildcard or relative path
- Use password authentication, private-key authentication, or both
- Automatically create missing remote directories
- Run selected tasks automatically when the app starts
- Show working task state and live activity in the UI

## Requirements

- Windows
- .NET 10 SDK
- Visual Studio / Visual Studio Insiders with WPF support

## NuGet Package

This project uses:

```xml
<PackageReference Include="SSH.NET" Version="2025.1.0" />
```

If needed, install it with:

```powershell
dotnet add package SSH.NET --version 2025.1.0
```

## Build

```powershell
dotnet build
```

## Run

```powershell
dotnet run
```

When you run from Visual Studio or `dotnet run`, the active `config.json` is stored next to the built application, usually here:

```text
bin\Debug\net10.0-windows\config.json
```

If you publish the app, `config.json` will live next to the published executable.

## Configuration Format

The app saves tasks to `config.json` using this structure:

```json
{
  "tasks": [
    {
      "taskName": "Website Assets",
      "runAtStartup": true,
      "localPath": "C:\\Projects\\MySite\\dist",
      "remotePath": "/var/www/mysite/dist",
      "host": "example.com",
      "port": 22,
      "username": "deploy",
      "password": "your-password",
      "privateKeyPath": "C:\\Keys\\id_ed25519",
      "ignoreList": [
        "*.dll",
        "*.pdb",
        "bin/",
        "obj/",
        "pack/zz.pak"
      ]
    }
  ]
}
```

## How To Use

1. Start the application.
2. Click `+ New Task`.
3. Fill in:
   - `Task Name`
   - `Local Path`
   - `Remote Path`
   - `Host`
   - `Port`
   - `Username`
   - `Server Password` and/or `Private Key Path`
4. Add ignore rules if needed.
5. Enable `Run this task automatically when the app opens` if you want auto-start.
6. Click `Save`.
7. Optionally click `Test Connection`.
8. Click `Start All` to apply the config and begin watching.

## Ignore Rules

Examples:

- `*.dll`
- `*.core`
- `bin/`
- `obj/`

Rules support:

- wildcard patterns
- exact relative file paths
- relative directory prefixes ending with `/`

## Task States

The UI shows working state for each task:

- `Working`: watcher is active or currently processing a file change
- `Not Working`: task is stopped, manual, errored, or disconnected

The detail panel also shows:

- current working state
- latest activity
- startup setting

## Authentication

Each task can use:

- password authentication
- private key authentication
- both together

If both are provided, SSH.NET can negotiate using the available methods.

## Notes

- The watcher uploads files only after a short debounce delay.
- The app skips ignored files before upload.
- The app validates that a task has either a password or a private key path before starting.
- Remote directories are created automatically before uploading files.
- Passwords are currently stored in plain text in `config.json`.

## Troubleshooting

### App starts and closes immediately

Check for:

```text
startup-error.log
```

This file is written next to the application if a startup exception occurs.

### Task does not start

Common reasons:

- `Local Path` does not exist
- `Host` or `Username` is empty
- both `Password` and `Private Key Path` are empty

### Connection test fails

Verify:

- server hostname and port
- username
- password or key path
- SSH access on the remote server

## Project Structure

```text
SyncWatch-SFTP/
  Models/
  Services/
  App.xaml
  App.xaml.cs
  MainWindow.xaml
  MainWindow.xaml.cs
  FileWatcher.csproj
```
