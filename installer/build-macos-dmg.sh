#!/usr/bin/env bash
set -euo pipefail

VERSION="1.0.0"
UNIVERSAL=false
PREBUILT_BIN=""

while [[ $# -gt 0 ]]; do
    case "$1" in
        --version)
            VERSION="$2"
            shift 2
            ;;
        --universal)
            UNIVERSAL=true
            shift
            ;;
        --binary)
            PREBUILT_BIN="$2"
            shift 2
            ;;
        *)
            echo "Unknown option: $1" >&2
            exit 1
            ;;
    esac
done

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PKG_DIR="$REPO_ROOT/src/MouseMover.MacOS"
OUT_DIR="$SCRIPT_DIR/output"
WORK_DIR="$(mktemp -d)"
trap 'rm -rf "$WORK_DIR"' EXIT

mkdir -p "$OUT_DIR"

echo "Building MouseMoverMac v$VERSION (universal=$UNIVERSAL)..."

BIN_PATH=""
if [[ -n "$PREBUILT_BIN" ]]; then
    BIN_PATH="$PREBUILT_BIN"
elif [[ "$UNIVERSAL" == "true" ]]; then
    swift build --package-path "$PKG_DIR" -c release --arch arm64 --arch x86_64
    BIN_PATH="$PKG_DIR/.build/apple/Products/Release/MouseMoverMac"
else
    swift build --package-path "$PKG_DIR" -c release
    BIN_DIR="$(swift build --package-path "$PKG_DIR" -c release --show-bin-path)"
    BIN_PATH="$BIN_DIR/MouseMoverMac"
fi

if [[ ! -f "$BIN_PATH" ]]; then
    echo "Error: compiled binary not found at $BIN_PATH" >&2
    exit 1
fi

APP_BUNDLE="$OUT_DIR/MouseMover.app"
rm -rf "$APP_BUNDLE"
mkdir -p "$APP_BUNDLE/Contents/MacOS" "$APP_BUNDLE/Contents/Resources"

cp "$BIN_PATH" "$APP_BUNDLE/Contents/MacOS/MouseMover"
chmod +x "$APP_BUNDLE/Contents/MacOS/MouseMover"

# Generate a clean native macOS AppIcon.icns programmatically using CoreGraphics (headless-safe).
ICONSET_DIR="$WORK_DIR/AppIcon.iconset"
mkdir -p "$ICONSET_DIR"
cat > "$WORK_DIR/gen_icon.swift" <<'EOF'
import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

let outputDir = CommandLine.arguments[1]
let sizes: [(Int, String)] = [
    (16, "icon_16x16.png"),
    (32, "icon_16x16@2x.png"),
    (32, "icon_32x32.png"),
    (64, "icon_32x32@2x.png"),
    (128, "icon_128x128.png"),
    (256, "icon_128x128@2x.png"),
    (256, "icon_256x256.png"),
    (512, "icon_256x256@2x.png"),
    (512, "icon_512x512.png"),
    (1024, "icon_512x512@2x.png"),
]

let colorSpace = CGColorSpaceCreateDeviceRGB()

for (px, filename) in sizes {
    guard let ctx = CGContext(
        data: nil,
        width: px,
        height: px,
        bitsPerComponent: 8,
        bytesPerRow: 0,
        space: colorSpace,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue
    ) else {
        fatalError("Failed to create CGContext for \(filename)")
    }

    let s = CGFloat(px)
    let inset = s * 0.08
    let badgeRect = CGRect(x: inset, y: inset, width: s - inset * 2, height: s - inset * 2)
    let cornerRadius = s * 0.22
    let badgePath = CGPath(roundedRect: badgeRect, cornerWidth: cornerRadius, cornerHeight: cornerRadius, transform: nil)

    ctx.saveGState()
    ctx.addPath(badgePath)
    ctx.clip()
    let gradColors = [
        CGColor(red: 0.08, green: 0.45, blue: 0.92, alpha: 1.0),
        CGColor(red: 0.14, green: 0.68, blue: 0.98, alpha: 1.0),
    ] as CFArray
    let gradient = CGGradient(colorsSpace: colorSpace, colors: gradColors, locations: [0.0, 1.0])!
    ctx.drawLinearGradient(gradient, start: CGPoint(x: 0, y: s), end: CGPoint(x: s, y: 0), options: [])
    ctx.restoreGState()

    // Stylized pointer cursor inside the rounded square.
    let pointer = CGMutablePath()
    pointer.move(to: CGPoint(x: s * 0.36, y: s * 0.76))
    pointer.addLine(to: CGPoint(x: s * 0.36, y: s * 0.26))
    pointer.addLine(to: CGPoint(x: s * 0.49, y: s * 0.38))
    pointer.addLine(to: CGPoint(x: s * 0.60, y: s * 0.20))
    pointer.addLine(to: CGPoint(x: s * 0.68, y: s * 0.25))
    pointer.addLine(to: CGPoint(x: s * 0.56, y: s * 0.42))
    pointer.addLine(to: CGPoint(x: s * 0.73, y: s * 0.43))
    pointer.closeSubpath()

    ctx.setFillColor(CGColor(red: 1, green: 1, blue: 1, alpha: 1))
    ctx.addPath(pointer)
    ctx.fillPath()

    // Subtle green active status dot.
    let dotSize = s * 0.16
    let dotRect = CGRect(x: s * 0.65, y: s * 0.65, width: dotSize, height: dotSize)
    ctx.setFillColor(CGColor(red: 0.22, green: 0.85, blue: 0.44, alpha: 1))
    ctx.fillEllipse(in: dotRect)
    ctx.setStrokeColor(CGColor(red: 1, green: 1, blue: 1, alpha: 1))
    ctx.setLineWidth(max(1, s * 0.02))
    ctx.strokeEllipse(in: dotRect)

    guard let image = ctx.makeImage() else {
        fatalError("Failed to create CGImage for \(filename)")
    }
    let outURL = URL(fileURLWithPath: outputDir).appendingPathComponent(filename)
    guard let dest = CGImageDestinationCreateWithURL(outURL as CFURL, UTType.png.identifier as CFString, 1, nil) else {
        fatalError("Failed to create PNG destination for \(filename)")
    }
    CGImageDestinationAddImage(dest, image, nil)
    guard CGImageDestinationFinalize(dest) else {
        fatalError("Failed to write \(filename)")
    }
}
EOF

swift "$WORK_DIR/gen_icon.swift" "$ICONSET_DIR"
iconutil -c icns "$ICONSET_DIR" -o "$APP_BUNDLE/Contents/Resources/AppIcon.icns"

cat > "$APP_BUNDLE/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleDevelopmentRegion</key>
    <string>en</string>
    <key>CFBundleExecutable</key>
    <string>MouseMover</string>
    <key>CFBundleIconFile</key>
    <string>AppIcon</string>
    <key>CFBundleIdentifier</key>
    <string>com.asafked.mousemover</string>
    <key>CFBundleInfoDictionaryVersion</key>
    <string>6.0</string>
    <key>CFBundleName</key>
    <string>Mouse Mover</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleShortVersionString</key>
    <string>${VERSION}</string>
    <key>CFBundleVersion</key>
    <string>${VERSION}</string>
    <key>LSMinimumSystemVersion</key>
    <string>13.0</string>
    <key>NSHighResolutionCapable</key>
    <true/>
    <key>NSPrincipalClass</key>
    <string>NSApplication</string>
</dict>
</plist>
EOF

xattr -cr "$APP_BUNDLE"
SIGN_IDENTITY="${MACOS_CODESIGN_IDENTITY:--}"
codesign --force --deep --sign "$SIGN_IDENTITY" "$APP_BUNDLE"

DMG_STAGING="$WORK_DIR/dmg-staging"
mkdir -p "$DMG_STAGING"
cp -R "$APP_BUNDLE" "$DMG_STAGING/"
ln -s /Applications "$DMG_STAGING/Applications"

DMG_PATH="$OUT_DIR/MouseMover-macOS.dmg"
rm -f "$DMG_PATH"
hdiutil create -volname "Mouse Mover" -srcfolder "$DMG_STAGING" -ov -format UDZO "$DMG_PATH"

if [[ "$SIGN_IDENTITY" != "-" ]]; then
    codesign --force --sign "$SIGN_IDENTITY" "$DMG_PATH"
fi

SUM_PATH="$OUT_DIR/SHA256SUMS-macOS.txt"
(cd "$OUT_DIR" && shasum -a 256 "MouseMover-macOS.dmg" > "SHA256SUMS-macOS.txt")

echo "Created $DMG_PATH"
cat "$SUM_PATH"
