#!/bin/bash
# © 2026 Mike Pollow, Digitalroots. All rights reserved.
set -e
repo="$(cd "$(dirname "$0")/.." && pwd)"
temp="$(wslpath "$(cmd.exe /c 'echo %TEMP%' 2>/dev/null | tr -d '\r')")"
work="$temp/zini-test"
rm -rf "$work"; mkdir -p "$work"
cp "$repo"/windows/tests/*.cs "$work/"
for f in Core Settings UpdateCheck L10n Toy Installer; do [ -f "$repo/windows/$f.cs" ] && cp "$repo/windows/$f.cs" "$work/"; done
cd "$work"
/mnt/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:exe /r:System.Drawing.dll /out:tests.exe $(ls *.cs) | grep -v 'Position des Symbols' || true
[ -f tests.exe ] || exit 1
code=0; ./tests.exe || code=$?
cd "$repo"; rm -rf "$work"; exit $code
