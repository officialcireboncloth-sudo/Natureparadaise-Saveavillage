# buka.sh "names" : opens fetched fbx in Blender and saves .blend, four at a time
cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; n=0; for g in $1; do "/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup -P lihat3.py -- "$(pwd -W)" $g 2>&1 | grep -E "BATAS|Error" & n=$((n+1)); [ $((n%4)) = 0 ] && wait; done; wait
