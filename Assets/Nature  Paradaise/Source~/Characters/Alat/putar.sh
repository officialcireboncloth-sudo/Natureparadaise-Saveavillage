# putar.sh who prefix "names": sheets of 5 garments, six sides each
cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter;w=$1;p=$2;set -- $3;k=0
while [ $# -gt 0 ]; do L="${@:1:5}";shift $(( $#<5?$#:5 ));rm -f ${p}${k}_*.png;( "/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup -P putar.py -- "$(pwd -W)" $w ${p}${k} $L 2>&1 </dev/null | grep -E "Error|File \"C";powershell -NoProfile -ExecutionPolicy Bypass -File kisi2.ps1 ${p}${k} ${p}${k}.png 6 </dev/null ) & k=$((k+1));done;wait
