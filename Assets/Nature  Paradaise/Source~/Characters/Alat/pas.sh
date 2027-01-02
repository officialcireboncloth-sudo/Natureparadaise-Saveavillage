# pas.sh "first body hair sx sy sz dx dy dz [back spread lift]" ... : fits several hairs at once (4 at a time), measures them, sheet tk.png
cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"; rm -f tk_*.png
one(){ "$B" -b --factory-startup -P pasangrambut.py -- "$W" $1 2>&1 | grep -E '^(RAMBUT |  File|[A-Za-z]*Error)'; set -- $1; "$B" -b --factory-startup -P cekrambut.py -- "$W" $2_$3 2>&1 | grep -E '^PAS|Error'; }
n=0; for a in "$@"; do one "$a" & n=$((n+1)); [ $((n%4)) = 0 ] && wait; done; wait
for a in "$@"; do set -- $a; for k in 0 1 2 3 4 5 6 7; do f=$(printf %03d $(($1+k))); cp tn_$f.png tk_$f.png; done; done; powershell -NoProfile -ExecutionPolicy Bypass -File kisi2.ps1 tk tk.png 8
