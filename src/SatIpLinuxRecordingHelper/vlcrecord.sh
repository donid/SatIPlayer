#!/bin/bash
[ -f "$1" ] || { echo "Usage: $0 <params-file>"; exit 1; }
source "$1"

timeout "$RECORDINGTIMESECONDS" cvlc "$URL" --sout="$OUTPUT"
