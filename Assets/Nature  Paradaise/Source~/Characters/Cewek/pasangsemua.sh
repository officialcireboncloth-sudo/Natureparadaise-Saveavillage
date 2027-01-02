B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; W="$(pwd -W)"; rm -f tn_*.png
p(){ "$B" -b --factory-startup -P pasangrambut.py -- "$W" "$@" 2>&1 | grep -E '^(RAMBUT|BULU|Trace|  File|[A-Za-z]*Error)'; }
p 0 cowok2 rrapi .145 .21 .135 0 -.005 1.018 .5 0 & p 4 cewek rpanjang .30 .35 .29 0 -.010 1.012 0 .006 & p 8 cewek rkuncir .33 .35 .36 0 .045 1.055 0 .024 &
[ -f rlurus.blend ] && p 12 cewek rlurus ${LURUS:-.29 .33 .29 0 -.010 1.012 0 .006} & wait; powershell -NoProfile -ExecutionPolicy Bypass -File kisi.ps1 tn tn.png 4
