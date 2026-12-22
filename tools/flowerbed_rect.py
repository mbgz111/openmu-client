import trimesh,numpy as np,sys
from PIL import Image
k=float(sys.argv[1])
sc=trimesh.load('/mnt/user-data/uploads/mu/ai/prove/aiuola/aiuola_tonda.glb'); m=sc.to_geometry()
tex=m.visual.material.baseColorTexture.convert('RGB')
pv=Image.open('/mnt/user-data/uploads/mu/ai/prove/aiuola/aiuola_ovale_anteprima_alto.png').convert('RGB')
strip=pv.crop((310,300,990,490)).resize((2048,512),Image.LANCZOS)
atlas=Image.new('RGB',(2048,1536)); atlas.paste(tex.resize((1024,1024)),(0,0)); atlas.paste(strip,(0,1024))
V=m.vertices; F=m.faces; UV=m.visual.uv
cx,cz=(V[:,0].max()+V[:,0].min())/2,(V[:,2].max()+V[:,2].min())/2
x=V[:,0]-cx; z=V[:,2]-cz; R=max(x.max(),z.max()); r=np.hypot(x,z); th=np.arctan2(z,x)
for name,A,B in [('FlowerBedRect6',3.1,1.1),('FlowerBedRect3',1.6,1.1)]:
    c=0.45; e=R-r
    cor=np.stack([np.sign(np.cos(th))*(A-c),np.sign(np.sin(th))*(B-c)],1); d=np.stack([np.cos(th),np.sin(th)],1)
    out=np.where((e<c)[:,None], cor+(c-e)[:,None]*d, cor*(r/(R-c))[:,None])
    nv=V.copy(); nv[:,0]=out[:,0]; nv[:,2]=out[:,1]
    uv=UV.copy(); uv[:,0]*=0.5; uv[:,1]=1-(1-uv[:,1])*(2/3)
    inner=(r<R-c*k)[F].all(1); fi=np.where(inner)[0]; newF=F.copy(); base=len(nv)
    ix=(A-c*k); iz=(B-c*k); wfrac=min(1.0,(ix/iz)/4.0)
    add_v=nv[F[fi]].reshape(-1,3)
    pu=np.clip(add_v[:,0]/ix*0.5+0.5,0.005,0.995)*wfrac; pvv=np.clip(add_v[:,2]/iz*0.5+0.5,0.01,0.99)
    auv=np.stack([pu,1-(1024+pvv*512)/1536],1)
    newF[fi]=base+np.arange(len(fi)*3).reshape(-1,3)
    mm=trimesh.Trimesh(np.vstack([nv,add_v]),newF,process=False,visual=trimesh.visual.TextureVisuals(uv=np.vstack([uv,auv]),image=atlas))
    mm.export(name+'.glb'); print(name,len(fi))
