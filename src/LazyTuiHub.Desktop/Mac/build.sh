#!/bin/sh
set -eu
here=$(CDPATH='' cd -- "$(dirname "$0")" && pwd)
output=$1
rid=$2
pack=$3
sh "$here/check-xcode.sh"
case "$rid" in
    osx-arm64) arch=arm64 ;;
    osx-x64) arch=x86_64 ;;
    *) echo "Unsupported AppKit target $rid" >&2; exit 1 ;;
esac
sdk=$(xcrun --sdk macosx --show-sdk-path)
mkdir -p "$(dirname "$output")"
cache=$(dirname "$output")/modules
target="$arch-apple-macos$(cat "$here/deployment-target")"
xcrun clang -target "$target" -isysroot "$sdk" -I "$pack" -c "$here/AppHost.c" -o "$output.o"
if [ "$#" -eq 4 ]; then
    review=$4
    xcrun clang -target "$target" -isysroot "$sdk" -c "$review/Schedule.c" -o "$output.review.o"
    set -- "$review/Review.swift" "$output.review.o"
else
    set --
fi
xcrun swiftc -parse-as-library -target "$target" -sdk "$sdk" -module-cache-path "$cache" \
    "$here"/*.swift "$@" "$output.o" "$pack/libnethost.a" -lc++ -Xlinker -export_dynamic -o "$output"
