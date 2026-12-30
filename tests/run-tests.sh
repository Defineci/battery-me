#!/bin/sh
# Builds and runs the logic tests with Mono (apt install mono-mcs mono-runtime libmono-system-windows-forms4.0-cil).
set -e
cd "$(dirname "$0")/.."
mkdir -p build
mcs -langversion:5 -warn:4 -codepage:utf8 -main:Tests -out:build/tests.exe \
    -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll \
    tests/Tests.cs src/*.cs src/Ui/*.cs src/Drivers/*.cs
mono build/tests.exe
