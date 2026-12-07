#!/bin/bash
# Builds LogiLight.app from a `dotnet publish` folder, ad-hoc signs it and zips it.
#   bundle.sh <publish dir> <icns file> <version> <out zip>
set -euo pipefail
PUB="$1"; ICNS="$2"; VERSION="$3"; ZIP="$4"
WORK="$(mktemp -d)"
APP="$WORK/LogiLight.app"

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R "$PUB/." "$APP/Contents/MacOS/"
cp "$ICNS" "$APP/Contents/Resources/LogiLight.icns"
cat > "$APP/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>LogiLight</string>
  <key>CFBundleDisplayName</key><string>LogiLight</string>
  <key>CFBundleIdentifier</key><string>io.github.wonderhunter.logilight</string>
  <key>CFBundleExecutable</key><string>LogiLight</string>
  <key>CFBundleIconFile</key><string>LogiLight</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>LSUIElement</key><true/>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
EOF
chmod +x "$APP/Contents/MacOS/LogiLight"

# ad-hoc signature: native libraries, then the main executable, then the bundle (Apple Silicon refuses unsigned code)
find "$APP/Contents/MacOS" -type f ! -name LogiLight | while read -r f; do codesign --force --sign - "$f"; done
codesign --force --sign - "$APP/Contents/MacOS/LogiLight"
codesign --force --sign - "$APP"
codesign --verify --verbose "$APP"

rm -f "$ZIP"
(cd "$WORK" && ditto -c -k --keepParent LogiLight.app "$OLDPWD/$ZIP")
echo "built $ZIP"
