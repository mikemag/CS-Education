#!/bin/sh
set -eu

if [ "$#" -eq 0 ]; then
    echo "Usage: $0 FILE.excalidraw [FILE.excalidraw ...]" >&2
    exit 2
fi

for scene do
    case "$scene" in
        *.excalidraw) ;;
        *) echo "Expected an .excalidraw file: $scene" >&2; exit 2 ;;
    esac
    if [ ! -f "$scene" ]; then
        echo "File not found: $scene" >&2
        exit 1
    fi
    npx --yes @excalidraw/cli@1.3.0 render --padding 0 --out "${scene%.excalidraw}.svg" -- "$scene"
done
