"""Structural audit for authored station/utility GLBs; not a visual acceptance claim."""
import json,struct,math
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
report={'records':[],'failures':[]}
def read_glb(path):
    raw=path.read_bytes();magic,version,length=struct.unpack_from('<III',raw)
    assert magic==0x46546c67 and version==2 and length==len(raw),'GLB header'
    jlen,jkind=struct.unpack_from('<II',raw,12);assert jkind==0x4e4f534a
    doc=json.loads(raw[20:20+jlen]);offset=20+jlen;binary=b''
    if offset<len(raw):
        blen,bkind=struct.unpack_from('<II',raw,offset);assert bkind==0x004e4942
        binary=raw[offset+8:offset+8+blen]
    return doc,binary
def accessor(doc,binary,index):
    a=doc['accessors'][index];view=doc['bufferViews'][a['bufferView']]
    typ={5126:'f',5125:'I',5123:'H',5121:'B'}[a['componentType']]
    count={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]
    fmt='<'+typ*count;size=struct.calcsize(fmt);stride=view.get('byteStride',size)
    base=view.get('byteOffset',0)+a.get('byteOffset',0)
    return [struct.unpack_from(fmt,binary,base+i*stride) for i in range(a['count'])]
for folder in ['stations','utility']:
    for path in sorted((ROOT/'assets'/folder).glob('*.glb')):
        errors=[];triangles=0;degenerate=0;opposed_normals=0;verts=0
        try:
            doc,binary=read_glb(path)
            for mesh in doc.get('meshes',[]):
                for p in mesh.get('primitives',[]):
                    assert p.get('mode',4)==4,'Nontriangle primitive'
                    attr=p['attributes'];assert 'POSITION'in attr and 'NORMAL'in attr and 'TEXCOORD_0'in attr,'Missing position/normal/UV'
                    points=accessor(doc,binary,attr['POSITION']);normals=accessor(doc,binary,attr['NORMAL']);uv=accessor(doc,binary,attr['TEXCOORD_0'])
                    assert len(points)==len(normals)==len(uv),'Attribute length mismatch'
                    assert all(math.isfinite(x) for row in points+normals+uv for x in row),'Nonfinite data'
                    assert all(.8<sum(x*x for x in n)<1.2 for n in normals),'Invalid normal length'
                    indices=[x[0] for x in accessor(doc,binary,p['indices'])] if 'indices'in p else list(range(len(points)))
                    assert len(indices)%3==0,'Triangle index count';assert max(indices)<len(points),'Index bounds'
                    verts+=len(points);triangles+=len(indices)//3
                    for i in range(0,len(indices),3):
                        a,b,c=[points[indices[i+j]] for j in range(3)]
                        u=[b[k]-a[k] for k in range(3)];v=[c[k]-a[k] for k in range(3)]
                        cross=(u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0])
                        if sum(x*x for x in cross)<1e-20:degenerate+=1
                        avg=[sum(normals[indices[i+j]][k] for j in range(3)) for k in range(3)]
                        denom=math.sqrt(sum(x*x for x in cross)*sum(x*x for x in avg))
                        if denom>0 and sum(cross[k]*avg[k] for k in range(3))/denom < -.01:opposed_normals+=1
            assert triangles>100,'Unexpected trivial mesh'
            assert triangles<80000,'Polygon budget exceeded'
            if degenerate:errors.append(f'{degenerate} degenerate triangles')
            if opposed_normals:errors.append(f'{opposed_normals} triangles opposed to averaged normals')
            for node in doc.get('nodes',[]):
                for key in ['translation','rotation','scale','matrix']:
                    assert all(math.isfinite(x) for x in node.get(key,[])),'Invalid transform'
        except Exception as exc:errors.append(str(exc))
        record={'id':path.stem,'triangles':triangles,'vertices':verts,'bytes':path.stat().st_size,'errors':errors,'visual_status':'pending_native_review'}
        report['records'].append(record)
        if errors:report['failures'].append({'id':path.stem,'errors':errors})
out=ROOT/'reports/station_asset_audit.json';out.write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
raise SystemExit(1 if report['failures'] else 0)
