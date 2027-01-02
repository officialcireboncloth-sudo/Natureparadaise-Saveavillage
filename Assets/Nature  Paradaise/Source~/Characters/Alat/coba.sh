cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"
"$B" -b --factory-startup -P pasang.py -- "$W" $1 $2 2>&1 | grep -E '^(JADI|LANTAI|Trace|  File|[A-Za-z]*Error)'
[ -f cowok.blend ] || exit 1
for k in ${3:-baru}; do ( "$B" -b --factory-startup -P pose.py -- "$W" $k p_$k 2>&1 | grep -E '^(Trace|  File|[A-Za-z]*Error)'; powershell -NoProfile -ExecutionPolicy Bypass -File kisi.ps1 p_$k pose_$k.png ) & done; wait
