#!/bin/sh
set -eu
root=$(CDPATH='' cd -- "$(dirname "$0")/../../.." && pwd)
expected=$(cat "$root/.xcode-version")
actual=$(xcodebuild -version)
sdk=$(xcrun --sdk macosx --show-sdk-path)
echo "$actual"
echo "macOS SDK: $sdk"
test "$(echo "$actual" | head -1)" = "Xcode $expected"
