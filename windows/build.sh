#!/bin/bash
# © 2026 Mike Pollow, Digitalroots. All rights reserved.
set -e
repo="$(cd "$(dirname "$0")/.." && pwd)"
temp="$(wslpath "$(cmd.exe /c 'echo %TEMP%' 2>/dev/null | tr -d '\r')")"
work="$temp/zini-build"
rm -rf "$work"; mkdir -p "$work"
cp "$repo"/windows/*.cs "$repo/assets/zini.ico" "$repo/assets/hiss.wav" "$repo/assets/meow.wav" "$repo"/assets/clips/*.png "$repo/assets/font/fredoka-medium.ttf" "$work/"
cd "$work"
resources=$(for f in *.png hiss.wav meow.wav fredoka-medium.ttf; do printf ' /resource:%s,%s' "$f" "$f"; done)
/mnt/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:winexe /optimize+ /win32icon:zini.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll $resources /out:Zini.exe $(ls *.cs)
mkdir -p "$repo/dist"
cp Zini.exe "$repo/dist/Zini.exe"
cd "$repo"; rm -rf "$work"
