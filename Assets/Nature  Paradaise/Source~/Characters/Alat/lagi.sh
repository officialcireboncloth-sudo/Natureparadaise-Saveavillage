cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter;B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"; rm -f gc_*.png gd_*.png
"$B" -b --factory-startup -P gerak.py -- "$W" cewek gc "rlurus gblussailor gplisket bot" "rpanjang ghudi gjeans bot" "rpanjang gcardipink grokpita bot" 2>&1 | grep -E "Error|File \"C" &
"$B" -b --factory-startup -P gerak.py -- "$W" cewek gd "rtinggi gvarsity gkulot bot" "rlurus gjaketdenim gkargo bot" "kepangdua gblus gpendekputih bot" 2>&1 | grep -E "Error|File \"C" & wait
for k in gc gd; do powershell -NoProfile -ExecutionPolicy Bypass -File kisi2.ps1 $k $k.png 4; done
