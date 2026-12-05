class Proofpurge < Formula
  desc "Zero-downtime database archiving, cascade purging, and cryptographic compliance CLI"
  homepage "https://proofpurge.dev"
  version "1.1.0"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/pravinsparrow123/proofpurge/releases/download/v1.1.0/proofpurge-v1.1.0-osx-arm64.tar.gz"
      sha256 "REPLACE_WITH_OSX_ARM64_SHA256"
    end
    on_intel do
      url "https://github.com/pravinsparrow123/proofpurge/releases/download/v1.1.0/proofpurge-v1.1.0-osx-x64.tar.gz"
      sha256 "REPLACE_WITH_OSX_X64_SHA256"
    end
  end

  on_linux do
    on_intel do
      url "https://github.com/pravinsparrow123/proofpurge/releases/download/v1.1.0/proofpurge-v1.1.0-linux-x64.tar.gz"
      sha256 "REPLACE_WITH_LINUX_X64_SHA256"
    end
    on_arm do
      url "https://github.com/pravinsparrow123/proofpurge/releases/download/v1.1.0/proofpurge-v1.1.0-linux-arm64.tar.gz"
      sha256 "REPLACE_WITH_LINUX_ARM64_SHA256"
    end
  end

  def install
    bin.install "proofpurge"
  end

  test do
    assert_match "1.1.0", shell_output("#{bin}/proofpurge --version")
  end
end
