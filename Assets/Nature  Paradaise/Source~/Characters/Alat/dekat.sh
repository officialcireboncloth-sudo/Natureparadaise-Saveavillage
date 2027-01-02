cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"; rm -f g1_* g2_* c1_* c2_*
g(){ "$B" -b --factory-startup -P dekat.py -- "$W" "$@" 2>&1 | grep -E 'Error|File "C:.Users'; }
g g1 0 cewek rpanjang rlurus r8 r11 r7 & g g2 0 cewek rtinggi r9 r12 r10 kepangdua & g c1 0 cowok racak belah ponisamping wolf cepak & g c2 0 cowok undercut rrapi gondrong kuncirkecil ikal & wait
for k in g1 g2 c1 c2; do powershell -NoProfile -ExecutionPolicy Bypass -File kisi2.ps1 $k $k.png 4 & done; wait
