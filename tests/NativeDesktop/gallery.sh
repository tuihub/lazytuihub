#!/bin/sh
set -eu
root=$(pwd)
out="$root/.local/ui-gallery"
mkdir -p "$out"
project=src/LazyTuiHub/LazyTuiHub.csproj
mode=${1:-}
set -- "-p:PluginSelectionFile=$root/tests/NativeDesktop/Gallery.plugins.props" "-p:ArtifactsPath=$out/build" -p:MacDesktopBuild=true
dotnet build "$project" "$@" --nologo
output=$(dotnet msbuild "$project" "$@" -getProperty:TargetDir -nologo)
app="${output}LazyTuiHub.app"
if [ "$mode" = "--review" ]; then
    WORKSPACE_REVIEW_APP="$app" WORKSPACE_REVIEW_GALLERY=1 exec sh tests/NativeDesktop/run.sh
fi
exec "$app/Contents/MacOS/LazyTuiHub" --desktop --database "$out/workspace.db"
