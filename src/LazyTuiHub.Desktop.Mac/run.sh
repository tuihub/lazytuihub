#!/bin/sh
set -eu
project=src/LazyTuiHub/LazyTuiHub.csproj
dotnet build "$project" -p:MacDesktopBuild=true --nologo
output=$(dotnet msbuild "$project" -p:MacDesktopBuild=true -getProperty:TargetDir -nologo)
exec "${output}LazyTuiHub.app/Contents/MacOS/LazyTuiHub" --desktop "$@"
