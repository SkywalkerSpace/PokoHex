#!/bin/sh
set -eu

web_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
repo_dir=$(dirname -- "$web_dir")
output="$repo_dir/artifacts/web"

dotnet publish "$web_dir/PokoHex.Web.csproj" \
    --configuration Release \
    --output "$output" \
    -p:DebugType=None \
    -p:DebugSymbols=false

test -f "$output/wwwroot/index.html"
test -f "$output/wwwroot/_framework/blazor.webassembly.js"
cp "$repo_dir/LICENSE.txt" "$output/wwwroot/LICENSE.txt"
printf '\nStatic site (Nginx document root): %s\n' "$output/wwwroot"
