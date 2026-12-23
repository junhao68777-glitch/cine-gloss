#!/usr/bin/env bash
set -euo pipefail

media_commit=8c6678b657ede1e7883fc164ef73ed483c7796c3
ffmpeg_commit=573f2b81ebd97da81def2ba762e81b0328547004
ndk_version=26.1.10909125
sdk=${ANDROID_HOME:?Set ANDROID_HOME to the Android SDK directory}
output=$(realpath -m -- "${1:?Pass the artifact output directory}")
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT

checkout_commit() {
    local url=$1 commit=$2 directory=$3
    git init -q "$directory"
    git -C "$directory" fetch --depth=1 "$url" "$commit"
    git -C "$directory" checkout -q --detach FETCH_HEAD
    test "$(git -C "$directory" rev-parse HEAD)" = "$commit"
}

"$sdk/cmdline-tools/latest/bin/sdkmanager" \
    "platforms;android-36" "ndk;$ndk_version" "cmake;3.22.1"
media="$work/media"
checkout_commit https://github.com/androidx/media.git "$media_commit" "$media"
module="$media/libraries/decoder_ffmpeg"
ffmpeg="$module/src/main/jni/ffmpeg"
checkout_commit https://github.com/FFmpeg/FFmpeg.git "$ffmpeg_commit" "$ffmpeg"

bash "$module/src/main/jni/build_ffmpeg.sh" "$module/src/main" \
    "$sdk/ndk/$ndk_version" linux-x86_64 21 dca truehd
grep -Fx '#define FFMPEG_LICENSE "LGPL version 2.1 or later"' "$ffmpeg/config.h"

printf '\nandroid.ndkVersion = "%s"\n' "$ndk_version" >> "$module/build.gradle.kts"
printf 'android.defaultConfig.ndk.abiFilters.add("arm64-v8a")\n' >> "$module/build.gradle.kts"
printf '\ntarget_link_options(ffmpegJNI PRIVATE "-Wl,-z,max-page-size=16384")\n' \
    >> "$module/src/main/jni/CMakeLists.txt"
(
    cd "$media"
    ./gradlew --no-daemon -PexternalBuildDir="$work/build" :lib-decoder-ffmpeg:assembleRelease
)

shopt -s nullglob
aars=("$work/build/lib-decoder-ffmpeg"/outputs/aar/*-release.aar)
if [[ ${#aars[@]} -ne 1 ]]; then
    printf 'Expected one release AAR under %s, found %s\n' \
        "$work/build/lib-decoder-ffmpeg/outputs/aar" "${#aars[@]}" >&2
    exit 1
fi
mkdir -p -- "$output"
artifact=media3-decoder-ffmpeg-1.11.1.aar
cp -- "${aars[0]}" "$output/$artifact"
cp -- "$ffmpeg/COPYING.LGPLv2.1" "$output/"
cp -- "$ffmpeg/config.h" "$output/ffmpeg-config.h"
(
    cd "$output"
    entries=$(unzip -Z1 "$artifact")
    jni_abis=$(awk -F / '$1 == "jni" && $2 != "" {print $2}' <<< "$entries" | sort -u)
    if [[ "$jni_abis" != arm64-v8a ]]; then
        printf 'Expected only arm64-v8a under jni/, found: %s\n' "$jni_abis" >&2
        exit 1
    fi
    unzip -p "$artifact" jni/arm64-v8a/libffmpegJNI.so > "$work/libffmpegJNI.so"
    test -s "$work/libffmpegJNI.so"
    readelf -h "$work/libffmpegJNI.so" > "$work/ffmpeg-elf.txt"
    grep -E 'Machine:.*AArch64' "$work/ffmpeg-elf.txt"
    "$sdk/ndk/$ndk_version/toolchains/llvm/prebuilt/linux-x86_64/bin/llvm-readelf" \
        -lW "$work/libffmpegJNI.so" > "$work/ffmpeg-segments.txt"
    awk '
        $1 == "LOAD" {
            print
            loads++
            if ($NF != "0x4000") misaligned++
        }
        END {
            if (!loads || misaligned) exit 1
        }
    ' "$work/ffmpeg-segments.txt" || {
        printf 'Expected every LOAD segment to have alignment 0x4000\n' >&2
        exit 1
    }
    nm -D --defined-only "$work/libffmpegJNI.so" > "$work/ffmpeg-symbols.txt"
    grep -E ' T JNI_OnLoad$' "$work/ffmpeg-symbols.txt"
    printf 'media3=%s\nffmpeg=%s\nndk=%s\n' "$media_commit" "$ffmpeg_commit" "$ndk_version" > revisions.txt
    sha256sum "$artifact" | tee SHA256SUMS
)
