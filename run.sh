#!/bin/sh
# Checks the Cosmos tools, builds the kernel, and boots it in QEMU.
# Usage: ./run.sh [--headless] [--vdb]
# --headless shows no window, only what the kernel writes to the serial port.
# --vdb lets vdb reach Rhodium from this computer, and from nowhere else.
# Stops at the first step that fails, with its status.

set -e
cd "$(dirname "$0")"

HEADLESS=""
VDB=""
for argument in "$@"; do
    case "$argument" in
        --headless) HEADLESS="--headless" ;;
        --vdb) VDB="--hostfwd tcp:127.0.0.1:28455-:28455" ;;
        *)
            echo "Usage: $0 [--headless] [--vdb]" >&2
            exit 2
            ;;
    esac
done

# Named, since the tools would otherwise build for this computer's own.
ARCHITECTURE="x64"
PROJECT="src/Rhodium.Kernel"

# In MB. Without it, the tools give 512, which a few pictures can fill.
MEMORY="1024"

cosmos check
cosmos build -a "$ARCHITECTURE" -p "$PROJECT"

exec cosmos run -a "$ARCHITECTURE" -p "$PROJECT" --memory "$MEMORY" $HEADLESS $VDB
