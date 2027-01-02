# ikon.sh who [names] : all pictures in four Blenders
cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter;w=$1;shift;for k in 0 1 2 3;do "/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup -P ikon.py -- "$(pwd -W)" $w $k 4 $* 2>&1 </dev/null | grep -E "Error|File \"C" & done;wait
