import numpy as np, math
M1 = np.array([[0.8189330101,0.3618667424,-0.1288597137],[0.0329845436,0.9293118715,0.0361456387],[0.0482003018,0.2643662691,0.6338517070]])
M2 = np.array([[0.2104542558,0.7936177850,-0.0040720468],[1.9779984951,-2.4285922050,0.4505937099],[0.0259040371,0.7827717662,-0.8086757660]])
Mrgb = np.array([[3.2409699419045226,-1.5373831775700935,-0.4986107602930034],[-0.9692436362808796,1.8759675015077202,0.04155505740717561],[0.05563007969699366,-0.2039769588889765,1.0569715142428786]])
M1inv = np.linalg.inv(M1); M2inv = np.linalg.inv(M2)
def oklch_rgb(L,C,H):
    h=math.radians(H); a=C*math.cos(h); b=C*math.sin(h)
    lp,mp,sp = M2inv @ np.array([L,a,b])
    l,m,s = lp**3, mp**3, sp**3
    xyz = M1inv @ np.array([l,m,s])
    lin = Mrgb @ xyz
    def g(c): return 12.92*c if c<=0.0031308 else 1.055*math.pow(c,1/2.4)-0.055
    return [max(0,min(1,g(c))) for c in lin]
def hx(L,C=0,H=0):
    r,g,b = oklch_rgb(L,C,H); return '#%02X%02X%02X'%(round(r*255),round(g*255),round(b*255))
def lum(L,C=0,H=0):
    r,g,b=oklch_rgb(L,C,H)
    def f(c): return c/12.92 if c<=0.04045 else math.pow((c+0.055)/1.055,2.4)
    R,G,B=f(r),f(g),f(b); return 0.2126*R+0.7152*G+0.0722*B
def cr(l1,c1,h1,l2,c2,h2):
    a,b=lum(l1,c1,h1),lum(l2,c2,h2); hi,lo=max(a,b),min(a,b); return (hi+0.05)/(lo+0.05)

print('=== DARK theme grays (DefaultDark, C=0) ===')
dark={'Gray1':0.96,'Gray2':0.75,'Gray3':0.6,'Gray4':0.65,'Gray5':0.45,'Gray6':0.25,'Gray7':0.225,'Gray8':0.2}
for k,v in dark.items(): print('%-6s L=%-6s %s' % (k,v,hx(v)))
print('White  L=0.275  '+hx(0.275))
print('Background L=0.3 (alpha=1)  '+hx(0.3))
print()
print('=== LIGHT theme grays (DefaultLight, C=0) ===')
light={'Gray1':0.35,'Gray2':0.5,'Gray3':0.575,'Gray4':0.65,'Gray5':0.8,'Gray6':0.92,'Gray7':0.94,'Gray8':0.96}
for k,v in light.items(): print('%-6s L=%-6s %s' % (k,v,hx(v)))
print('Background L=0.995  '+hx(0.995))
print()
print('=== DARK contrast ratios (vs Background L=0.3) ===')
for k,v in dark.items(): print('%s on Background: %.2f:1' % (k, cr(v,0,0,0.3,0,0)))
print('White on Background: %.2f:1' % cr(0.275,0,0,0.3,0,0))
print()
print('=== LIGHT contrast ratios (vs Background L=0.995) ===')
for k,v in light.items(): print('%s on Background: %.2f:1' % (k, cr(v,0,0,0.995,0,0)))
print()
def adj(v,a): return v+(1-v)*a if a>0 else v+v*a
print('=== DARK SkyBlue accent (hue=235, lightAdj=0.36, chromaAdj=0.2) ===')
for i,(L,C) in enumerate([(0.96,0.025),(0.75,0.188),(0.6,0.213),(0.65,0.168),(0.45,0.093),(0.25,0.036),(0.225,0.028),(0.2,0.018)],1):
    la = adj(L, 0.36*0.1 if i==1 else 0.36)
    ca = adj(C, 0.2*0.25 if i==1 else 0.2)
    print('Color%d  L=%.3f C=%.4f -> %s' % (i, la, ca, hx(la,ca,235)))
print()
print('=== LIGHT SkyBlue accent ===')
for i,(L,C) in enumerate([(0.35,0.025),(0.5,0.188),(0.575,0.213),(0.65,0.168),(0.8,0.093),(0.92,0.036),(0.94,0.028),(0.96,0.018)],1):
    la = adj(L, 0.36*0.1 if i==1 else 0.36)
    ca = adj(C, 0.2*0.25 if i==1 else 0.2)
    print('Color%d  L=%.3f C=%.4f -> %s' % (i, la, ca, hx(la,ca,235)))
