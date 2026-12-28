# SAT>IP Recording Schedule Server

A .NET 10 Blazor Server app (runs as a systemd service) for scheduling TV recordings with a Radzen Scheduler.

The app does not record anything itself:

- **Create Task** runs `SatIpLinuxRecordingHelper "<channel>" "yyyy-MM-dd HH:mm" <minutes> "<outfile>" ["<profile>"]` with the Start field, the minutes from Start to End, the output file name and the output profile from the form (one of `OutputProfiles` or any typed text, preset to `OutputProfileDefault`; left out when the box is empty).
  Start and End are the real recording times (programme times plus safety margins); Duration shows the programme length without margins.
  Changing a margin moves Start or End and keeps the programme times.
- Scheduled recordings are read from `ParamsDirectory/vlcrecordparams_*.txt` and shown in the scheduler.
  The view refreshes automatically when files change.
- Clicking a scheduled recording opens its details; **Delete** removes its params file.

```
# Preparation:
# open firewall port, if ufw is enabled:
sudo ufw allow in 5080/tcp comment 'SatIpRecordingScheduler'
```

## Pre-filling the form from the URL

Query parameters only set the starting values of the new-task form. Nothing is created until **Create Task** is pressed.

| Parameter     | Meaning                                                                 |
|---------------|-------------------------------------------------------------------------|
| `title`       | Title; output file = sanitized title + `OutputFileExtension`            |
| `channel`     | Incoming channel name (mapped via `SatIpChannelMapping`) or recording channel name |
| `start`       | Programme start: `yyyy-MM-ddTHH:mm`, `yyyy-MM-dd HH:mm`, `dd.MM.yyyy HH:mm` or `yyyyMMddHHmm`. The Start field shows it minus `marginStart` |
| `durationMinutes` | Programme length in minutes, without margins (default 60). The End field shows start + durationMinutes + `marginEnd` |
| `marginStart` | Minutes before start (default `DefaultSafetyMarginStart`)               |
| `marginEnd`   | Minutes after end (default `DefaultSafetyMarginEnd`)                    |
| `outputProfile` | Output profile, one of `OutputProfiles` or any other text (default `OutputProfileDefault`; empty = no profile argument) |

Example: `http://server:5080/?title=Wonka&channel=VOX&start=2026-12-23T20:15&durationMinutes=140`

## Configuration (`appsettings.json`)

| Key                      | Default                            |
|--------------------------|------------------------------------|
| `Urls`                   | `http://0.0.0.0:5080`              |
| `HelperPath`             | `./SatIpLinuxRecordingHelper` (relative to `HelperWorkingDirectory`) |
| `HelperWorkingDirectory` | empty = application directory      |
| `HelperTimeoutSeconds`   | `30`                               |
| `ParamsDirectory`        | `/tmp/SatIpLinuxRecordingHelper/`  |
| `OutputFileExtension`    | `.mp4`                             |
| `OutputProfileDefault`   | `mp4_h264_crf_40percent` (profile preset in the form) |
| `OutputProfiles`         | `["mpg", "ts", "mp4_h264_cbr", "mp4_h264_crf_40percent", "mp4_h264_crf_26percent"]` (suggestions in the Profile box) |
| `DefaultSafetyMarginStart` | `10`                            |
| `DefaultSafetyMarginEnd`   | `10`                            |
| `Culture`                | `de-DE`                            |
| `SatIpChannelMapping`    | `"incoming;recording"` entries; `NICHT_VORHANDEN` = channel not available |

## Build, test, deploy

```
dotnet test SatIpRecordingScheduler.slnx
dotnet publish src/SatIpRecordingScheduler -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Copy the **whole** `publish` folder to the server, not just the executable. The page needs `wwwroot/` and
`SatIpRecordingScheduler.staticwebassets.endpoints.json` next to the executable; without them the browser shows an empty page.
The app finds these files next to the executable, whatever folder it is started from.

For the systemd unit, see `deploy/satip-recording-scheduler.service`.
