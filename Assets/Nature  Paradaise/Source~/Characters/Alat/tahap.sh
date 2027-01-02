cd C:/Users/USER/AppData/Local/Temp/claude/s/420092395159/scratchpad/karakter; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; W="$(pwd -W)"; rm -f ta_*.png tb_*.png tc_*.png td_*.png
[ "$1" = lewat ] || "$B" -b --factory-startup -P dasar.py -- "$W" 2>&1 | grep -E '^(RUAS|MATA|JADI|Trace|  File|[A-Za-z]*Error)'
"$B" -b --factory-startup -P pakaian.py -- "$W" 2>&1 | grep -E "^(LAPIS|PAKAIAN|KAKI|Trace|  File|[A-Za-z]*Error)"
"$B" -b --factory-startup -P dandan.py -- "$W" 2>&1 | grep -E '^(PAS|TUTUP|Trace|  File|[A-Za-z]*Error)'
lari(){ "$B" -b --factory-startup -P pose2.py -- "$W" "$@" 2>&1 | grep -E '^(Trace|[A-Za-z]*Error)'; powershell -NoProfile -ExecutionPolicy Bypass -File kisi.ps1 $1 $1.png 4; }
lari ta "Badan,Mata,Alis,Rambut,Kemeja,Jeans,Bot" gerak & lari tb "Badan,Mata,Alis,Rambut,KemejaPolos,Bawahan,Sepatu" diam & lari td "Badan,Mata,Alis,Rambut,Kemeja,Jeans,Bot" dekat & lari tc "Badan,Mata,Alis,Rambut,Atasan,Jeans,Sepatu" gerak & wait
