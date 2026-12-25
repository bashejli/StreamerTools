# Streamer Tools

Control your stream from your phone. A free, open-source Windows app. No phone app to install: scan a QR code and go.

## Features

- Mic mute, master volume and per-app headphone mixer
- OBS control: go live, scenes, sources, stream mixer, live timer
- Smart buttons, mix presets and custom layouts
- CPU and GPU monitor
- YouTube live chat
- Alerts for Super Chats, Super Stickers and memberships

## Requirements

- Windows 10 or 11
- PC and phone on the same network
- OBS Studio 28 or newer (for stream controls)

## Getting started

1. Download the latest release, extract it and run `StreamerTools.exe`.
2. Allow access on **Private networks** when Windows Firewall asks.
3. Scan the QR code with your phone.
4. In OBS, open **Tools > WebSocket Server Settings** and enable the server.

### YouTube chat (optional)

Create a YouTube Data API v3 key in Google Cloud Console and save it in `%APPDATA%\StreamerTools\youtube-key.txt`.

## Build from source

Install the .NET 10 SDK, then run `dotnet run`.

## Security

The connection is unencrypted HTTP on your local network. Use it only on networks you trust, and do not share the QR code or link on stream.

## License

MIT. Uses NAudio (MIT), QRCoder (MIT) and LibreHardwareMonitor (MPL-2.0).