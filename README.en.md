<p align="center">
  <img src="docs/assets/banner.png" alt="Mika Engine" width="720">
</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-a61cff.svg" alt="License: MIT"></a>
  <img src="https://img.shields.io/badge/platform-Windows-ff55ff" alt="Platform: Windows">
  <a href="https://github.com/wh-snuwman/Mika"><img src="https://img.shields.io/badge/made%20with-Mika-a61cff" alt="Made with Mika"></a>
</p>

<p align="center">
  <a href="README.md">한국어</a> · <b>English</b>
</p>

## What is Mika Engine?

Mika Engine is a Windows game engine for making 2D and 3D games by moving back and forth between blocks and code. The editor, the runner and the games you make are all written in the [Mika](https://github.com/wh-snuwman/Mika) language.

One object is one Mika file, and the block view is just another way of looking at that file. Edit a block and the code changes; edit the code and the blocks change.

## Status

Mika Engine is under active development. There is no downloadable release yet, so you need to build it yourself, and features and the project file format may change.

The detailed guides in `docs/` are written in Korean.

## Features

- **Blocks and code**: edit the same file as blocks or as code. Code that blocks cannot express is kept as it is.
- **Code editor**: completion, file tabs, per-file undo and familiar shortcuts. It also creates and edits data files in the game folder, such as text, JSON and CSV.
- **Projects and git**: create and open projects in any folder; the editor terminal starts there. Commit, branch, pull and push from the source control side bar.
- **Settings and data**: search settings to adjust the autosave delay, block snapping distance, or Enter key behavior for autocomplete. The editor also includes a one-step reset and a spreadsheet-like database page.
- **2D and 3D**: scenes, hierarchy, physics and cameras. In 3D there are terrain, models, light and shadows, first person and climbing.
- **Online**: build multiplayer games with server and join blocks. In code you can use WebSocket, TCP, UDP, web requests and a web server.
- **Database and live variables**: use database blocks to store and query rows. Inspect game variables and object fields in the editor while a game is running.
- **With AI**: talk to an AI to build games from the terminal CLI or from the AI tab in the editor. Choose Claude, ChatGPT or Gemini.
- **Easy distribution**: a game exported to an exe runs without the `mika` compiler.
- **Safety check**: scans a game from someone else for dangerous code and warns you before it runs.

## Getting started

You need Windows and the [`mika` compiler](https://github.com/wh-snuwman/Mika) on your PATH.

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1
& ".\Mika Engine.exe"
```

To build games by talking to an AI in the terminal, run the CLI.

```powershell
& ".\Mika Engine CLI.exe"
```

## Documentation

- [Getting started](docs/guide/getting-started.md): requirements, build, run, folders
- [Editor guide](docs/guide/editor.md): projects, terminal and git, code editor, window layout, scenes, hierarchy
- [Blocks and code](docs/guide/blocks-and-code.md): game folder, variables, windows, exe build
- [CLI](docs/guide/cli.md): make games with AI in the terminal
- [Online](docs/ONLINE.md): server, join and network blocks
- [Database](docs/DATABASE.md): database blocks and server-side data
- [3D](docs/3d): terrain, light, animation, climbing
- [Security](SECURITY.md): how to report a vulnerability and the audit record

The full index is in [docs/README.md](docs/README.md).

## Samples

The `samples` folder has example games. Open a working copy from **파일 → 예제에서 시작…** (File → Start from an example) in the editor.

- 2D: brick breaker, catch the stars, jump game
- 3D: seeded island, hand-made island, island crossing, cliff climbing, light and particles
- Online: server, join a server, moving together, ranking server

## Security

Please report vulnerabilities using the method in the [security policy](SECURITY.md) instead of a public issue. The engine's check is only a warning and does not sandbox a game, so do not run games you do not trust.

## License

Released under the [MIT License](LICENSE). Copyright belongs to snuwman (white studio).
