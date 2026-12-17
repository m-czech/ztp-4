#!/usr/bin/env bash
# Kompilacja ecCodes (biblioteka C + narzędzia CLI) ze źródeł na Linuksie.
# Najpierw budowana jest libaec (kompresja CCSDS, używana w GRIB2 ECMWF), bo
# ecCodes >= 2.42 wymaga libaec >= 1.1.4 z plikami konfiguracyjnymi CMake.
#
# Wymagania (Debian/Ubuntu):
#   apt-get install cmake g++ make curl ca-certificates libopenjp2-7-dev
#
# Zmienne środowiskowe (opcjonalne):
#   ECCODES_VERSION  wersja ecCodes           (domyślnie 2.50.0)
#   LIBAEC_VERSION   wersja libaec            (domyślnie 1.1.4)
#   PREFIX           katalog instalacji       (domyślnie /opt/eccodes)
#   JOBS             liczba wątków kompilacji (domyślnie nproc)
#
# Ten sam skrypt jest używany w Dockerfile (etap "eccodes-build").
set -euo pipefail

ECCODES_VERSION="${ECCODES_VERSION:-2.50.0}"
LIBAEC_VERSION="${LIBAEC_VERSION:-1.1.4}"
PREFIX="${PREFIX:-/opt/eccodes}"
JOBS="${JOBS:-$(nproc)}"
WORKDIR="$(mktemp -d)"
trap 'rm -rf "$WORKDIR"' EXIT

# $1 = URL archiwum .tar.gz, $2 = katalog docelowy
fetch() {
    mkdir -p "$2"
    curl -fsSL "$1" | tar -xz -C "$2" --strip-components=1
}

# $1 = katalog źródeł, dalej = dodatkowe opcje CMake
cmake_build_install() {
    local src="$1"; shift
    cmake -S "$src" -B "$src/_build" \
        -DCMAKE_BUILD_TYPE=Release \
        -DCMAKE_INSTALL_PREFIX="$PREFIX" \
        -DCMAKE_INSTALL_LIBDIR=lib \
        -DCMAKE_PREFIX_PATH="$PREFIX" \
        "$@"
    cmake --build "$src/_build" --parallel "$JOBS"
    cmake --install "$src/_build"
}

echo ">> libaec ${LIBAEC_VERSION}"
fetch "https://github.com/MathisRosenhauer/libaec/releases/download/v${LIBAEC_VERSION}/libaec-${LIBAEC_VERSION}.tar.gz" "$WORKDIR/libaec"
cmake_build_install "$WORKDIR/libaec" -DBUILD_TESTING=OFF

echo ">> ecCodes ${ECCODES_VERSION}"
fetch "https://confluence.ecmwf.int/download/attachments/45757960/eccodes-${ECCODES_VERSION}-Source.tar.gz" "$WORKDIR/eccodes"
cmake_build_install "$WORKDIR/eccodes" \
    -DENABLE_FORTRAN=OFF \
    -DENABLE_NETCDF=OFF \
    -DENABLE_EXAMPLES=OFF \
    -DENABLE_TESTS=OFF \
    -DENABLE_AEC=ON \
    -DENABLE_JPG=ON \
    -DENABLE_JPG_LIBOPENJPEG=ON \
    -DENABLE_JPG_LIBJASPER=OFF \
    -DENABLE_PNG=OFF

"$PREFIX/bin/codes_info"
