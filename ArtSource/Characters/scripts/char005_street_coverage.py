"""Fixed intended Street coverage in the bind pose, independent of fit panels."""
def expected(p,rig,height,cuff_margin=.035):
    ankle=max(rig.data.bones['foot_'+side].head_local.z for side in ['l','r'])+.025
    if abs(p.x)<.31 and ankle<p.z<height*.57:return True
    neck=rig.data.bones['neck_01'].head_local.z
    if abs(p.x)<.14:return height*.57<=p.z<neck-.15
    for side in ['l','r']:
        arm=rig.data.bones['upperarm_'+side];fore=rig.data.bones['lowerarm_'+side];hand=rig.data.bones['hand_'+side]
        if (p-hand.head_local).dot((hand.head_local-fore.head_local).normalized())>=-cuff_margin:continue
        for a,b in [(arm.head_local,fore.head_local),(fore.head_local,hand.head_local)]:
            direction=b-a;t=(p-a).dot(direction)/direction.length_squared;q=a+direction*max(0,min(1,t))
            if (p-q).length<.16 and -.03<t<1.03:return True
    return False
