# SatIpLinuxRecordingHelper

This small tool was created to make Sat>IP recordings with VLC easier on Linux.

```
# Preparation:
# Install 'at' task scheduling tool, if it is missing:
sudo apt install at
# open firewall ports, if ufw is enabled:
sudo ufw allow 554/tcp comment 'RTSP SAT>IP for VLC'
sudo ufw allow in 9000:9511/udp comment 'SAT>IP for VLC'
```

```
Usage:
SatIpLinuxRecordingHelper M3U_ChannelName RecordingStartDateTime RecordingTimeInMinutes Filename [OutputProfileId]

Example:
./SatIpLinuxRecordingHelper "6. Pro Sieben" "2026-12-22 19:21" 45 "pro7test.mp4" mp4_h264_crf_40percent
```

It just creates a task with the Linux 'at' tool, which starts the script
'vlcrecord.sh' (needs to be in the application directory and have the 'executable' flag set) at the given RecordingStartDateTime.

'vlcrecord.sh' then just starts 'cvlc' (VLC without GUI) with the given parameters and a timeout of the wanted recording duration.

'M3U_ChannelName' refers to the names in the file 'satip_favorites.json' (needs to be in the application directory) which has to look like this:

```
[
  {
    "Name": "1. Das Erste HD",
    "Url": "rtsp://sat.ip/?src=1\u0026freq=11494\u0026pol=h\u0026ro=0.35\u0026msys=dvbs2\u0026mtype=8psk\u0026plts=on\u0026sr=22000\u0026fec=23\u0026pids=0,17,18,5100,5101,5102,5104"
  },
  {
    "Name": "2. ZDF HD",
    "Url": "rtsp://sat.ip/?src=1\u0026freq=11362\u0026pol=h\u0026ro=0.35\u0026msys=dvbs2\u0026mtype=8psk\u0026plts=on\u0026sr=22000\u0026fec=23\u0026pids=0,17,18,6100,6110,6120,6130"
  }
]
```
