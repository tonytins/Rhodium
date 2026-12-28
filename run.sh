#!/bin/sh
# Checks the Cosmos tools, builds the kernel, and boots it in QEMU.
# Usage: ./run.sh [--headless]
# --headless shows no window, only what the kernel writes to the serial port.
# Stops at the first step that fails, with its status.

set -e
cd "$(dirname "$0")"

HEADLESS=""
for argument in "$@"; do
    case "$argument" in
        --headless) HEADLESS="--headless" ;;
        *)
            echo "Usage: $0 [--headless]" >&2
            exit 2
            ;;
    esac
done

# Named, since the tools would otherwise build for this computer's own.
ARCHITECTURE="x64"
PROJECT="src/Rhodium.Kernel"

cosmos check
cosmos build -a "$ARCHITECTURE" -p "$PROJECT"
exec cosmos run -a "$ARCHITECTURE" -p "$PROJECT" $HEADLESS
