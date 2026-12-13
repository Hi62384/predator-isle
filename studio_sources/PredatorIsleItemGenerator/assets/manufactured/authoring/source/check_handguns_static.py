"""Bpy-free source contract test. Does not execute Blender or claim render/topology QA."""
import json, math, collections
import lane_handguns as lane

class MockWeapon:
    def __init__(self,i,label,category):
        self.id=i; self.label=label; self.parts=collections.Counter(); self.pivots={}; self.points=[]; self.mesh_stats=[]
    def pt(self,p):
        assert len(p)==3 and all(math.isfinite(v) for v in p), (self.id,p)
        self.points.append(p)
    def primitive(self,kind,n,part):
        assert part in ('fixed','slide','magazine','hammer','trigger','cylinder','crane'),part
        self.parts[part]+=1
    def box(self,n,c,size,mat='steel',bevel=0,part='fixed'):
        assert all(v>0 for v in size),(n,size)
        self.primitive('box',n,part)
        for d in (-1,1): self.pt(tuple(c[i]+d*size[i]/2 for i in range(3)))
    def profile(self,n,p,w,x=0,mat='steel',bevel=0,part='fixed'):
        assert w>0 and len(p)>=3,n
        for d in (-1,1):
            for y,z in p: self.pt((x+d*w/2,y,z))
        self.primitive('profile',n,part)
    def cylinder(self,n,a,b,r,mat='steel',vertices=24,part='fixed'):
        assert r>0 and a!=b,n
        self.pt(a);self.pt(b);self.primitive('cylinder',n,part)
    def tube(self,n,a,b,r,inner,mat='steel',vertices=24,part='fixed'):
        assert 0<inner<r,(n,inner,r)
        self.cylinder(n,a,b,r,mat,vertices,part)
    def sphere(self,n,c,s,mat='steel',part='fixed'):
        self.box(n,c,tuple(v*2 for v in s),mat,0,part)
    def line(self,n,ps,r,mat='steel',part='fixed'):
        assert r>0 and len(ps)>1,n
        for p in ps:self.pt(p)
        self.primitive('line',n,part)
    def mesh(self,n,vs,fs,mat='steel',part='fixed',bevel=0):
        edges=collections.Counter()
        for f in fs:
            assert len(f)>=3 and all(0<=v<len(vs) for v in f),(n,f)
            assert len(set(f))==len(f),(n,f)
            for a,b in zip(f,f[1:]+f[:1]): edges[tuple(sorted((a,b)))]+=1
        assert all(c==2 for c in edges.values()),(n,collections.Counter(edges.values()))
        for v in vs:self.pt(v)
        self.primitive('mesh',n,part)
        self.mesh_stats.append({'name':n,'verts':len(vs),'faces':len(fs),'watertight_edge_contract':True})
    def pivot(self,part,xyz,axis='X',motion='rotation'):
        assert axis in ('X','Y','Z') and motion in ('rotation','translation')
        self.pivots[part]={'position':xyz,'axis':axis,'motion':motion}
    def finish(self,notes=''):
        assert set(self.parts)-{'fixed'}==set(self.pivots),(self.id,self.parts,self.pivots)
        return {'id':self.id,'components':sum(self.parts.values()),'parts':dict(self.parts),'pivots':self.pivots,
                'approx_point_bounds_m':[[min(p[i] for p in self.points),max(p[i] for p in self.points)] for i in range(3)],
                'custom_closed_mesh_contracts':self.mesh_stats,'notes':notes}
class MockAPI:
    def weapon(self,*args):return MockWeapon(*args)

if __name__=='__main__':
    result=lane.build_all(MockAPI())
    assert [r['id'] for r in result]==list(lane.ROSTER)
    assert len(lane.build_all(MockAPI(),only={'Glock17'}))==1
    print(json.dumps({'validation':'Static API/geometry-contract only; Blender render/unwrap/topology remain assembler-owned', 'assets':result},indent=2))
