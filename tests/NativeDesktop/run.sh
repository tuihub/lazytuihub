#!/bin/sh
set -eu
root=$(pwd)
project=src/LazyTuiHub/LazyTuiHub.csproj
dotnet build "$project" --nologo
property() { dotnet msbuild "$project" "-getProperty:$1" -nologo; }
rid=$(property NETCoreSdkPortableRuntimeIdentifier)
pack=$(property _MacPack)
host=$(dirname "$(property TargetPath)")
out="$root/.local/appkit-review"
mkdir -p "$out"
run=$(mktemp -d "$out/run.XXXXXX")
stage="$run/host"
mkdir "$stage"
fixture=tests/NativeDesktop/Fixture/LazyTuiHub.Plugin.TuiHub.TransferFixture.csproj
dotnet build "$fixture" --nologo
fixture_dll=$(dotnet msbuild "$fixture" -getProperty:TargetPath -nologo)
for file in "$host"/*; do
    case "$(basename "$file")" in LazyTuiHub.Mac|plugins) continue ;; esac
    ln -s "$file" "$stage/"
done
mkdir "$stage/plugins"
for file in "$host"/plugins/*; do
    if [ "$(basename "$file")" != plugins.json ]; then ln -s "$file" "$stage/plugins/"; fi
done
mkdir "$stage/plugins/lazytuihub.plugin.tuihub.transferfixture"
ln -s "$fixture_dll" "$stage/plugins/lazytuihub.plugin.tuihub.transferfixture/"
node --input-type=module - "$host/plugins/plugins.json" "$stage/plugins/plugins.json" "$fixture_dll" <<'JS'
import {readFileSync, writeFileSync} from 'node:fs';
import {basename} from 'node:path';
const [source, target, dll] = process.argv.slice(2);
const manifest = JSON.parse(readFileSync(source));
manifest.push({id: "lazytuihub.plugin.tuihub.transferfixture", assembly: basename(dll), required: false});
writeFileSync(target, JSON.stringify(manifest));
JS
sh src/LazyTuiHub.Desktop/Mac/build.sh "$stage/LazyTuiHub.Mac" "$rid" "$pack" "$root/tests/NativeDesktop"
WORKSPACE_REVIEW_OUTPUT="$run" node tests/NativeDesktop/feed.mjs "$stage/LazyTuiHub.Mac" --desktop --plugin-directory "$stage/plugins" --database "$run/workspace.db"
test -f "$run/result"
mkdir "$run/account"
Access__Enabled=true Access__AdminUser=reviewer Access__AdminPassword="$(uuidgen)" WORKSPACE_REVIEW_OUTPUT="$run/account" \
    "$stage/LazyTuiHub.Mac" --desktop --plugin-directory "$stage/plugins" --database "$run/account/workspace.db"
test -f "$run/account/result"
echo "AppKit review: $run"
