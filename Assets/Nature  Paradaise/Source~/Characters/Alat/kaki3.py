import bpy,sys,numpy as np
D=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=D+'/cowok.blend');S=bpy.context.scene;rig=bpy.data.objects['Armature']
def d(s):
    a=rig.matrix_world@rig.pose.bones[f'mixamorig:{s}Foot'].head;b=rig.matrix_world@rig.pose.bones[f'mixamorig:{s}ToeBase'].head;v=b-a;k=1 if s=='Left' else -1;return np.degrees(np.arctan2(v.x*k,-v.y)),a.z
for n in('Idle','Walking','Running','Hoeing','Chopping Tree','Watering Plant','Sickle','Hold Two Hands'):
    c=[x for x in bpy.data.actions if x.name.endswith('| '+n)]
    if not c:print('KK tak ada',n);continue
    act=c[0];rig.animation_data_create();rig.animation_data.action=act
    if act.slots:rig.animation_data.action_slot=act.slots[0]
    f=act.frame_range;o={'Left':[],'Right':[]}
    for t in np.linspace(0,1,9):
        S.frame_set(int(f[0]+(f[1]-f[0])*t))
        for s in o:
            g,z=d(s)
            if z<.12:o[s].append(round(float(g)))
    print('KK',n,o)
