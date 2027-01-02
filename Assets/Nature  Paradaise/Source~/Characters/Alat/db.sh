# db.sh out who "names" : close photos, one Blender per garment
cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"; rm -f ${1}_*; n=0
for g in $3; do "$B" -b --factory-startup -P dekatbaju.py -- "$W" ${1}_$(printf %02d $n) $2 $g 2>&1 | grep -E "Error|File \"C:.Users" & n=$((n+1)); [ $((n%4)) = 0 ] && wait; done; wait; powershell -NoProfile -ExecutionPolicy Bypass -File kisi2.ps1 $1 $1.png 3
