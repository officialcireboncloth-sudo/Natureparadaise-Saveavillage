# lb.sh prefix "who hair top+bottom" ... : photographs outfits, four at a time
cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"; P=$1; shift; rm -f ${P}_*; n=0
for o in "$@"; do "$B" -b --factory-startup -P lihatbaju.py -- "$W" $P $((n*5)) $o 2>&1 | grep -E 'Error|File "C:.Users' & n=$((n+1)); [ $((n%4)) = 0 ] && wait; done; wait; powershell -NoProfile -ExecutionPolicy Bypass -File kisi2.ps1 $P $P.png 5
