#!/bin/bash
# Keyboard Mouse Locker のビルド用スクリプト (Linux 上から Windows 向けに publish する)
set -euo pipefail
cd "$(dirname "$0")"

if [ -x "$HOME/workspace/dotnet-sdk-8/dotnet" ]; then
  export DOTNET_ROOT="$HOME/workspace/dotnet-sdk-8"
  export PATH="$DOTNET_ROOT:$PATH"
fi

# /tmp が小さい環境があるため、テンポラリはホーム側に向ける
export TMPDIR="${TMPDIR:-$HOME/workspace/.tmp}"
mkdir -p "$TMPDIR"

dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
echo "ビルド完了: publish/KeyboardMouseLocker.exe"
ls -lh publish/
