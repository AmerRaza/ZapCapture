# ZapCapture

ZapCapture is a simple Windows screen recording application (MVP) built with .NET 9 and WPF.

## Features

- Screen recording for Windows
- Desktop application UI (WPF)

## Tech Stack

- C# / .NET 9 (`net9.0-windows`)
- WPF + Windows Forms
- FFmpeg-based recording dependencies (FFMpegCore / SharpAvi / Accord.Video.FFMPEG)
- NAudio for audio capture

## Project Structure

- `src/ZapCapture/` — main application
- `tests/ZapCapture.Tests/` — tests
- `ZapCapture.sln` — solution file

## Getting Started

### Prerequisites

- Windows
- [.NET 9 SDK](https://dotnet.microsoft.com/download)

### Build and run

```bash
dotnet build ZapCapture.sln
dotnet run --project src/ZapCapture/ZapCapture.csproj
```

## License

Licensed under the [Apache License 2.0](LICENSE).
