#!/usr/bin/env bash
# Copies the expected states of the speaking bubble's model from Pocket, which writes them from the reference,
# krystal-chat's speakingPresence.js (tks-pocket/scripts/presence-golden.mjs), so one set of traces holds every port.
# Run tks-pocket's script first when the reference changes; the parity tests fail until this port follows.
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
pocket="${1:-$here/../tks-pocket}"
cp "$pocket"/feature/assistant/src/test/resources/presence/*.json "$here/tests/Desktop.Tests/presence/"
