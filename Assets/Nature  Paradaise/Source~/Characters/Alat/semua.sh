cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter
bash bj.sh "$(cat semua.txt)" > semua.log 2>&1
B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; for w in cowok cewek; do "$B" -b --factory-startup -P tulang.py -- "$(pwd -W)" $w 2>&1 </dev/null | grep -E "jadi|Error"; done
for w in cowok cewek; do bash bagian.sh $w "$(awk -v w=$w '$1==w{print $2}' bj.txt | tr '\n' ' ')" | grep -vc mulus; done
grep -c "pas dibuang" semua.log; grep -i error semua.log
