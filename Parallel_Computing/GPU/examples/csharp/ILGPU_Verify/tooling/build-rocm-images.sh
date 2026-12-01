#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# This integer-only kernel uses three HIP index builtins and no device libraries.
# Compile the checked ILGPUC output with upstream Clang's HIP device frontend.
sed '/^#include <hip\/hip_runtime.h>$/d; /^#include <hip\/hip_fp16.h>$/d' Stamp.hip > "$work/stamp.hip"
mkdir -p rocm
for arch in gfx{801,802,803,805,810,900,902,904,906,908,909,90a,90c,942,950,1010,1011,1012,1013,1030,1031,1032,1033,1034,1035,1036,1100,1101,1102,1103,1150,1151,1152,1153,1200,1201}; do
  clang -x hip --offload-device-only --no-gpu-bundle-output --offload-arch="$arch" -nogpuinc -nogpulib \
    -O2 -mcode-object-version=5 '-D__global__=__attribute__((global))' \
    '-DhipBlockIdx_x=__builtin_amdgcn_workgroup_id_x()' \
    '-DhipBlockDim_x=__builtin_amdgcn_workgroup_size_x()' \
    '-DhipThreadIdx_x=__builtin_amdgcn_workitem_id_x()' \
    "$work/stamp.hip" -o "rocm/$arch.hsaco"
done
