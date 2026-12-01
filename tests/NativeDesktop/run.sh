#!/bin/sh
set -eu
root=$(pwd)
project=src/LazyTuiHub/LazyTuiHub.csproj
if [ -n "${WORKSPACE_REVIEW_APP:-}" ]; then
    app=$WORKSPACE_REVIEW_APP
else
    dotnet build "$project" -p:MacDesktopBuild=true --nologo
    output=$(dotnet msbuild "$project" -p:MacDesktopBuild=true -getProperty:TargetDir -nologo)
    app="${output}LazyTuiHub.app"
fi
executable="$app/Contents/MacOS/LazyTuiHub"
out="$root/.local/appkit-review"
mkdir -p "$out"
run=$(mktemp -d "$out/run.XXXXXX")
stage="$run/host"
mkdir "$stage"
fixture=tests/NativeDesktop/Fixture/LazyTuiHub.Plugin.TuiHub.TransferFixture.csproj
dotnet build "$fixture" --nologo
fixture_dll=$(dotnet msbuild "$fixture" -getProperty:TargetPath -nologo)
mkdir -p "$stage/plugins"
for file in "$app"/Contents/Resources/plugins/*; do
    if [ "$(basename "$file")" != plugins.json ]; then ln -s "$file" "$stage/plugins/"; fi
done
mkdir "$stage/plugins/lazytuihub.plugin.tuihub.transferfixture"
cp "$fixture_dll" "$stage/plugins/lazytuihub.plugin.tuihub.transferfixture/"
node --input-type=module - "$app/Contents/Resources/plugins/plugins.json" "$stage/plugins/plugins.json" "$fixture_dll" <<'JS'
import {readFileSync, writeFileSync} from 'node:fs';
import {basename} from 'node:path';
const [source, target, dll] = process.argv.slice(2);
const manifest = JSON.parse(readFileSync(source));
manifest.push({id: "lazytuihub.plugin.tuihub.transferfixture", assembly: basename(dll), required: false});
writeFileSync(target, JSON.stringify(manifest));
JS
if [ "${1:-}" = "--preview" ]; then
    WORKSPACE_REVIEW_PREVIEW=1 WORKSPACE_REVIEW_OUTPUT="$run" exec node tests/NativeDesktop/feed.mjs "$executable" --desktop --plugin-directory "$stage/plugins" --database "$run/workspace.db"
fi
xcodebuild -quiet -project src/LazyTuiHub.Desktop.Mac/Native/WorkspaceUI.xcodeproj -scheme WorkspaceReview \
    -configuration Debug -derivedDataPath "$out/xcode" build
cp "$out/xcode/Build/Products/Debug/libWorkspaceReview.dylib" "$stage/plugins/lazytuihub.plugin.tuihub.transferfixture/"
if [ "${WORKSPACE_REVIEW_GALLERY:-}" = 1 ]; then
    WORKSPACE_REVIEW_OUTPUT="$run" "$executable" --desktop --plugin-directory "$stage/plugins" --database "$run/workspace.db"
    test -f "$run/result"
    echo "Gallery review: $run"
    exit 0
fi
WORKSPACE_REVIEW_OUTPUT="$run" node tests/NativeDesktop/feed.mjs "$executable" --desktop --plugin-directory "$stage/plugins" --database "$run/workspace.db"
test -f "$run/result"
mkdir "$run/account"
Access__Enabled=true Access__AdminUser=reviewer Access__AdminPassword="$(uuidgen)" WORKSPACE_REVIEW_OUTPUT="$run/account" \
    "$executable" --desktop --plugin-directory "$stage/plugins" --database "$run/account/workspace.db"
test -f "$run/account/result"
echo "AppKit review: $run"
