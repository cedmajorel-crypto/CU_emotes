# Cinématique inverse des jambes de la Groove (CU Emotes 1.3, 09/12/2026).
# Usage : python -I cinematique_jambes.py <mesures.txt> <resultats.json>
# Entrée : lignes « Legs (standing, no emote) » du journal BepInEx (diagnostic [Debug] LogAngles = true, joueur
#          debout immobile, tourné à droite). Sortie : angles « absolu » cuisse / tibia / pied, à l'écran, pour
#          pied à plat et pointe à 35 / 37,5 / 40°, glissement des pointes, propositions de clés intermédiaires.
# Constantes : v1, v2 = vecteurs hanche→genou et genou→cheville à 0° (prefab SAW-01, unités) ; `coins_pied` = coins
# en pixels du pied de SAW-01 (contour et contacts au sol), pied à 0° ; ancre de cheville (0,21 ; 0,51). Valables pour SAW-01 seulement.
import math as m, re, sys
lignes=open(sys.argv[1],encoding='utf-8',errors='replace').read().splitlines()
def lire(l):
    d={}
    for nom,z,px,py,jx,jy in re.findall(r"(\w+) z=(-?[\d,]+) pivot=\((-?[\d,]+);(-?[\d,]+)\) joint=\((-?[\d,]+);(-?[\d,]+)\)",l):
        f=lambda s:float(s.replace(',','.')); d[nom]=dict(z=f(z),pivot=(f(px),f(py)),joint=(f(jx),f(jy)))
    return d
mes=[lire(l) for l in lignes]
moy=lambda k,c:sum(x[k][c] if c=='z' else 0 for x in mes)/len(mes)
def moyv(k,c): return (sum(x[k][c][0] for x in mes)/len(mes), sum(x[k][c][1] for x in mes)/len(mes))
PX=8
R=lambda v,a:(v[0]*m.cos(m.radians(a))-v[1]*m.sin(m.radians(a)), v[0]*m.sin(m.radians(a))+v[1]*m.cos(m.radians(a)))
add=lambda a,b:(a[0]+b[0],a[1]+b[1]); sub=lambda a,b:(a[0]-b[0],a[1]-b[1])
v1=(0.124,-0.968); v2=(0.089,-0.857); L1,L2=m.hypot(*v1),m.hypot(*v2)
al1,al2=m.degrees(m.atan2(v1[1],v1[0])),m.degrees(m.atan2(v2[1],v2[0]))
# Points du pied de SAW-01, mesurés en pixels : coins (x, y) comptés depuis le coin haut-gauche de l'image du pied
# (6×11 px, 8 px par unité), pied à 0°. Seuls servent : le contour extérieur du pied (test « passe sous le sol »,
# point le plus bas) et les points de contact au sol debout (pointe, talon). Mesures notées à la main.
coins_pied=[(0,7), (0,6), (1,10), (2,11), (3,11), (3,0), (4,11), (4,0), (5,10), (5,0), (6,3), (6,2), (6,1), (6,0)]
# Conversion en unités, par rapport à l'ancre de la cheville (0,21 ; 0,51) ; centre de l'image en (0,375 ; 0,6875).
pts=sorted(set((cx/8-0.375-0.21, 0.6875-cy/8-0.51) for cx,cy in coins_pied))
def pied(A,z): return [add(A,R(p,z)) for p in pts]
def fk(H,t,c,p):
    K=add(H,R(v1,t)); A=add(K,R(v2,t+c)); return K,A,pied(A,t+c+p)
def ik(H,A):
    d=sub(A,H); D=m.hypot(*d)
    if D>L1+L2-1e-9: return None
    base=m.degrees(m.atan2(d[1],d[0])); a=m.degrees(m.acos((L1*L1+D*D-L2*L2)/(2*L1*D)))
    b1=base+a; K=add(H,(L1*m.cos(m.radians(b1)),L1*m.sin(m.radians(b1))))
    b2=m.degrees(m.atan2(A[1]-K[1],A[0]-K[0])); t=b1-al1; tc=b2-al2; return t,tc-t
ss=lambda x:x*x*(3-2*x)
res={}
for cote in "FB":
    H=moyv("Thigh"+cote,"joint"); A0=moyv("Foot"+cote,"joint")
    zt,zc,zf=moy("Thigh"+cote,'z'),moy("Crus"+cote,'z'),moy("Foot"+cote,'z')
    # contrôle : la FK avec les angles mesurés retrouve la cheville mesurée
    _,Achk,_=fk(H,zt,zc-zt,zf-zc)
    P=pied(A0,zf); SOL=min(p[1] for p in P)
    sol=[i for i,p in enumerate(P) if p[1]<SOL+1/16]
    iT=max(sol,key=lambda i:P[i][0]); iH=min(sol,key=lambda i:P[i][0])
    T=P[iT]
    print(f"[{cote}] hanche ({H[0]:+.3f};{H[1]:+.3f}) cheville ({A0[0]:+.3f};{A0[1]:+.3f}) ; debout cuisse {zt:+.1f} tibia {zc:+.1f} pied {zf:+.1f} (à l'écran) ; écart FK {m.dist(Achk,A0)*PX:.2f} px")
    print(f"     sol y={SOL:+.3f} ; pointe x={T[0]:+.3f}, talon x={P[iH][0]:+.3f} ; longueur au sol {(T[0]-P[iH][0])*PX:.1f} px")
    plat=ik(H,A0); plat=(plat[0],plat[1],zf-(plat[0]+plat[1]))
    out={'plat':plat}
    for deg in (35,37.5,40):
        z=zf-deg; A=sub(T,R(pts[iT],z)); r=ik(H,A)
        if r is None: print("     pointe",deg,"impossible"); continue
        out[deg]=(r[0],r[1],z-(r[0]+r[1]))
    def mesure(q):
        K,A,Pq=fk(H,*q); return (Pq[iT][0]-T[0])*PX,(Pq[iT][1]-SOL)*PX,(Pq[iH][1]-SOL)*PX,(min(p[1] for p in Pq)-SOL)*PX,K
    for k,q in out.items():
        dx,hy,hh,lo,K=mesure(q)
        print(f"     {str(k):>5}: cuisse {q[0]:+7.2f} tibia {q[1]:+7.2f} pied {q[2]:+7.2f} | à l'écran {q[0]:+.1f}/{q[0]+q[1]:+.1f}/{sum(q):+.1f} | pointe dx {dx:+.2f} h {hy:+.2f} px, talon h {hh:+.2f} px, plus bas {lo:+.2f} px, genou x {(K[0]-H[0])*PX:+.1f} px")
    res[cote]=(out,mesure,H)
    for deg in (35,37.5,40):
        if deg not in out: continue
        pire=0; bas=9
        for i in range(201):
            s=ss(i/200); q=[a+(b-a)*s for a,b in zip(out[deg],plat)]
            dx,hy,_,lo,_=mesure(q); pire=max(pire,m.hypot(dx,hy)); bas=min(bas,lo)
        print(f"     transition {deg}° <-> plat : glissement max pointe {pire:.2f} px, point le plus bas {bas:+.2f} px")
import json; json.dump({c:{str(k):v for k,v in res[c][0].items()} for c in res},open(sys.argv[2],'w'))
print("--- propositions (pointe 35°) ---")
for cote in "FB":
    out,mesure,H=res[cote]
    H=moyv("Thigh"+cote,"joint"); A0=moyv("Foot"+cote,"joint"); zf=moy("Foot"+cote,'z')
    P=pied(A0,zf); SOL=min(p[1] for p in P); sol=[i for i,p in enumerate(P) if p[1]<SOL+1/16]; iT=max(sol,key=lambda i:P[i][0]); T=P[iT]
    def cle(frac):
        z=zf-35*frac; A=sub(T,R(pts[iT],z)); t,c=ik(H,A); return (t,c,z-(t+c))
    for fr in ([0.5],[1/3,2/3]):
        ks=[out['plat']]+[cle(f) for f in fr]+[out[35]]
        pire=0; bas=9
        for j in range(len(ks)-1):
            for i in range(101):
                s=ss(i/100); q=[a+(b-a)*s for a,b in zip(ks[j],ks[j+1])]
                dx,hy,_,lo,_=mesure(q); pire=max(pire,m.hypot(dx,hy)); bas=min(bas,lo)
        print(f"[{cote}] {len(fr)} clé(s) : "+" ; ".join(f"{f:.2f}-> ({k[0]:+.1f}, {k[1]:+.1f}, {k[2]:+.1f})" for f,k in zip(fr,ks[1:-1]))+f" | glissement max {pire:.2f} px, plus bas {bas:+.2f} px")
hs=[x["ThighF"]["joint"][1] for x in mes]; print("respiration : hanche y de %.3f à %.3f (%.2f px)"%(min(hs),max(hs),(max(hs)-min(hs))*8))
