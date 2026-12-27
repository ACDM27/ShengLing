#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
out="$PWD/dist"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
mkdir -p "$out"
bundle="$tmp/声令桌面.app"
bin="$bundle/Contents/MacOS/ShengLing"
mkdir -p "$bundle/Contents/MacOS" "$bundle/Contents/Resources" "$tmp/AppIcon.iconset"
cp Info.plist "$bundle/Contents/"
plutil -lint "$bundle/Contents/Info.plist"
for size in 16 32 128 256 512; do
  sips -z "$size" "$size" Icon.png --out "$tmp/AppIcon.iconset/icon_${size}x${size}.png" >/dev/null
  sips -z "$((size*2))" "$((size*2))" Icon.png --out "$tmp/AppIcon.iconset/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$tmp/AppIcon.iconset" -o "$bundle/Contents/Resources/AppIcon.icns"
for arch in arm64 x86_64; do
  xcrun swiftc -swift-version 5 -parse-as-library -target "$arch-apple-macosx14.0" -O -o "$tmp/$arch" *.swift
done
lipo -create "$tmp/arm64" "$tmp/x86_64" -output "$bin"
lipo "$bin" -verify_arch x86_64 arm64
lipo -archs "$bin"
codesign --force --sign - --identifier com.acdm27.shengling.desktop "$bundle"
codesign --verify --strict --deep --verbose=2 "$bundle"
"$bin" --self-check
"$bin" --preview-ui "$out/Setup.png"
mkdir -p "$tmp/disk"
cp -R "$bundle" "$tmp/disk/"
ln -s /Applications "$tmp/disk/Applications"
cp README.md "$tmp/disk/使用说明.md"
ditto -c -k --sequesterRsrc --keepParent "$bundle" "$out/ShengLing-macOS-universal.zip"
hdiutil create -ov -volname '声令桌面' -srcfolder "$tmp/disk" -format UDZO "$out/ShengLing-macOS-universal.dmg"
hdiutil verify "$out/ShengLing-macOS-universal.dmg"
cd "$out"
shasum -a 256 *.dmg *.zip > SHA256SUMS.txt
cat SHA256SUMS.txt
