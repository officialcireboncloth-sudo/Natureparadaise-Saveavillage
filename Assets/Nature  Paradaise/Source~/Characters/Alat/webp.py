import bpy,sys,glob,os
D=sys.argv[-1]
for f in sorted(glob.glob(D+'/acuan/*.webp')+glob.glob(D+'/acuan/*.jpg')):
    im=bpy.data.images.load(f);n=os.path.splitext(f)[0]+'.png';print('GAMBAR',os.path.basename(f),im.size[:]);im.file_format='PNG';im.filepath_raw=n;im.save()
