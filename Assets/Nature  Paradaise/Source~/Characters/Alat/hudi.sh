# hudi.sh who prefix "hair top [bag]" ... : one Blender, one sheet
cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter;w=$1;p=$2;shift 2
"/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup -P hudi.py -- "$(pwd -W)" $w $p "$@" 2>&1 </dev/null | grep -E "Error|File \"C|line "
powershell -NoProfile -ExecutionPolicy Bypass -File kisi2.ps1 ${p} ${p}.png 6 </dev/null
