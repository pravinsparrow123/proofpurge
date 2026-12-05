#!/usr/bin/env sh
set -eu

REPO="${PROOFPURGE_REPO:-pravinsparrow123/proofpurge}"
VERSION="${PROOFPURGE_VERSION:-}"

# 1. Detect OS and architecture
OS_RAW="$(uname -s)"
ARCH_RAW="$(uname -m)"

case "$OS_RAW" in
  Linux)  OS="linux" ;;
  Darwin) OS="osx" ;;
  *)
    echo "Error: Unsupported OS '$OS_RAW'. ProofPurge supports Linux and macOS." >&2
    exit 1
    ;;
esac

case "$ARCH_RAW" in
  x86_64|amd64) ARCH="x64" ;;
  aarch64|arm64) ARCH="arm64" ;;
  *)
    echo "Error: Unsupported architecture '$ARCH_RAW'." >&2
    exit 1
    ;;
esac

RID="${OS}-${ARCH}"

# 2. Resolve version
if [ -z "$VERSION" ]; then
  VERSION="$(curl -fsSL "https://api.github.com/repos/${REPO}/releases/latest" | grep '"tag_name"' | head -n 1 | sed -E 's/.*"([^"]+)".*/\1/')"
fi

if [ -z "$VERSION" ]; then
  echo "Error: Could not determine latest ProofPurge release version." >&2
  exit 1
fi

ARCHIVE="proofpurge-${VERSION}-${RID}.tar.gz"
BASE_URL="https://github.com/${REPO}/releases/download/${VERSION}"

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

echo "Downloading ProofPurge ${VERSION} (${RID})..."
curl -fsSL "${BASE_URL}/${ARCHIVE}" -o "${TMP_DIR}/${ARCHIVE}"
curl -fsSL "${BASE_URL}/checksums.txt" -o "${TMP_DIR}/checksums.txt"

# 3. Verify SHA-256 checksum
EXPECTED_SHA="$(grep " ${ARCHIVE}\$" "${TMP_DIR}/checksums.txt" | awk '{print $1}' | head -n 1)"
if [ -z "$EXPECTED_SHA" ]; then
  echo "Error: Checksum for ${ARCHIVE} not found in checksums.txt." >&2
  exit 1
fi

if command -v sha256sum >/dev/null 2>&1; then
  ACTUAL_SHA="$(sha256sum "${TMP_DIR}/${ARCHIVE}" | awk '{print $1}')"
elif command -v shasum >/dev/null 2>&1; then
  ACTUAL_SHA="$(shasum -a 256 "${TMP_DIR}/${ARCHIVE}" | awk '{print $1}')"
else
  echo "Error: Neither sha256sum nor shasum found to verify download." >&2
  exit 1
fi

if [ "$EXPECTED_SHA" != "$ACTUAL_SHA" ]; then
  echo "Error: SHA-256 verification failed! Expected ${EXPECTED_SHA}, got ${ACTUAL_SHA}." >&2
  exit 1
fi
echo "SHA-256 verified (${ACTUAL_SHA})."

# 4. Extract and install binary
tar -xzf "${TMP_DIR}/${ARCHIVE}" -C "${TMP_DIR}"
chmod +x "${TMP_DIR}/proofpurge"

INSTALL_DIR="/usr/local/bin"
if [ -w "$INSTALL_DIR" ]; then
  mv "${TMP_DIR}/proofpurge" "${INSTALL_DIR}/proofpurge"
elif command -v sudo >/dev/null 2>&1 && sudo -n true 2>/dev/null; then
  sudo mv "${TMP_DIR}/proofpurge" "${INSTALL_DIR}/proofpurge"
else
  INSTALL_DIR="${HOME}/.local/bin"
  mkdir -p "$INSTALL_DIR"
  mv "${TMP_DIR}/proofpurge" "${INSTALL_DIR}/proofpurge"
  echo "Installed to ${INSTALL_DIR}/proofpurge."
  case ":${PATH}:" in
    *":${INSTALL_DIR}:"*) ;;
    *) echo "Add '${INSTALL_DIR}' to your PATH: export PATH=\"\$PATH:${INSTALL_DIR}\"" ;;
  esac
fi

echo "ProofPurge installed successfully:"
"${INSTALL_DIR}/proofpurge" --version || true
