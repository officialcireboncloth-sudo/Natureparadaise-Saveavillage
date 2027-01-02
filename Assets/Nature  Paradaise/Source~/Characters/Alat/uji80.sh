cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"; rm -f uk_* uc_*
u(){ "$B" -b --factory-startup -P ujikepala.py -- "$W" "$@" 2>&1 | grep -E 'UJI|Error|File "C:.Users' > u_$1.txt; }
u 0 cewek rlurus r10 r12 r7 r8 & u 40 cewek r9 r11 rtinggi rpanjang kepangdua & u 80 cowok racak rrapi belah undercut cepak & u 120 cowok gondrong kuncirkecil ponisamping wolf ikal & wait
cat u_0.txt u_40.txt u_80.txt u_120.txt; for f in uk_0[89]?.png uk_1??.png; do mv $f uc_${f#uk_}; done; for k in uk uc; do powershell -NoProfile -ExecutionPolicy Bypass -File kisi2.ps1 $k $k.png 8; done
