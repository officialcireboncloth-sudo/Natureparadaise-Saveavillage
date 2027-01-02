# bj.sh "names" : fits the listed garments from bj.txt, four at a time
cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"; n=0
for g in $1; do l=$(grep -E "^[a-z]+ $g " bj.txt); "$B" -b --factory-startup -P pasangbaju.py -- "$W" $l 2>&1 | grep -E '^BJ (lapis|pas)|Error|File "C:.Users' > pj_$g.txt & n=$((n+1)); [ $((n%4)) = 0 ] && wait; done; wait; for g in $1; do cat pj_$g.txt; done
