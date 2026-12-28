using UnityEngine;
using System.Collections.Generic;

namespace Oisiku.Boxes
{
    // World-space clearances shared by the floor overlay and installation checks.
    internal static class PlacementSpace
    {
        public static Bounds Front(Vector3 point,Vector3 forward,float width,float depth)
        {
            forward.y=0;
            forward.Normalize();
            float x=Mathf.Abs(forward.x), z=Mathf.Abs(forward.z);
            return new Bounds(new Vector3(point.x,.5f,point.z),
                new Vector3(width*z+depth*x,.9f,width*x+depth*z));
        }

        public static Bounds Queue(Vector3 first,Vector3 forward,int count,float spacing)
        {
            float span=Mathf.Max(0,count-1)*spacing;
            return Front(first-forward*(span*.5f),forward,1f,span+.9f);
        }

        public static Bounds Shelf(Vector3 visit,Vector3 forward)
            =>Front(visit,forward,1.5f,1f);

        public static Bounds Chair(Vector3 seat,Vector3 forward)
            =>Front(seat-forward*.18f,forward,1.5f,1.15f);

        public static Bounds Service(Vector3 point,Vector3 forward)
            =>Front(point,forward,1.5f,1f);
    }

    // Visual only. The preview never registers as furniture or a navigation obstacle.
    internal sealed class FurniturePreview
    {
        internal readonly GameObject root = new GameObject("Furniture preview");
        readonly Material ghost, lines;
        readonly Mesh mesh;
        readonly Vector3[] centers;
        readonly Color32[] colors;
        readonly GameObject grid = new GameObject("Placement cells");
        readonly float step;
        readonly int nx,nz;
        enum Cell { Floor, Footprint, Reserved, Access, Blocked }
        readonly Cell[] access;
        static readonly Color32[] Palette={
            new Color32(0,0,0,83),
            new Color32(255,192,20,255), new Color32(0,205,235,115),
            new Color32(0,245,255,255), new Color32(255,45,55,255)
        };

        public FurniturePreview(Bounds floor,float unit)
        {
            root.SetActive(false);
            var shader=Resources.Load<Shader>("PlacementGhost");
            ghost=new Material(shader);
            lines=new Material(shader){renderQueue=3001};
            lines.SetFloat("_Grid",1);
            // Keep the floor fixed in world space while the furniture moves and rotates.
            grid.transform.position=floor.center+Vector3.up*.015f;
            step=FurnitureCells.Step(unit);
            nx=Mathf.RoundToInt(floor.size.x/step); nz=Mathf.RoundToInt(floor.size.z/step);
            centers=new Vector3[nx*nz];
            access=new Cell[centers.Length];
            colors=new Color32[centers.Length*12];
            var vertices=new Vector3[colors.Length];
            var triangles=new int[centers.Length*30];
            for(int i=0;i<centers.Length;i++)
            {
                centers[i]=new Vector3(i%nx-(nx-1)*.5f,0,i/nx-(nz-1)*.5f)*step;
                int start=i*12;
                for(int j=0;j<4;j++)
                {
                    var corner=new Vector3(j<2?-1:1,0,j==0 || j==3?-1:1);
                    int a=start+j,b=start+(j+1)%4,k=i*30+j*6;
                    vertices[a]=centers[i]+corner*(step*.445f);
                    vertices[a+8]=vertices[a+4]=centers[i]+corner*(step*.375f);
                    triangles[k]=a; triangles[k+1]=b; triangles[k+2]=a+4;
                    triangles[k+3]=b; triangles[k+4]=b+4; triangles[k+5]=a+4;
                }
                int fill=i*30+24;
                triangles[fill]=start+8; triangles[fill+1]=start+9; triangles[fill+2]=start+10;
                triangles[fill+3]=start+8; triangles[fill+4]=start+10; triangles[fill+5]=start+11;
                Paint(i,Cell.Floor);
            }
            mesh=new Mesh{name="Placement outlines"};
            if(vertices.Length>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices=vertices;
            mesh.triangles=triangles;
            mesh.colors32=colors;
            for(int i=0;i<centers.Length;i++) centers[i]+=floor.center;
            mesh.RecalculateNormals();
            grid.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=grid.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=lines;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public Material Material=>ghost;

        // Copy only the mesh hierarchy, excluding stock, labels and gameplay components.
        public void CopyModel(Transform source)
        {
            foreach(var filter in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                var t=filter.transform;
                while(t!=source && t.gameObject.activeSelf) t=t.parent;
                if(t!=source) continue;
                var part=new GameObject(filter.name).transform;
                part.SetParent(root.transform,false);
                part.localPosition=Quaternion.Inverse(source.rotation)*(filter.transform.position-source.position);
                part.localRotation=Quaternion.Inverse(source.rotation)*filter.transform.rotation;
                part.localScale=filter.transform.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                var materials=new Material[filter.sharedMesh.subMeshCount];
                System.Array.Fill(materials,ghost);
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterials=materials;
            }
        }

        public void FinishModel()
        {
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.SetPropertyBlock(null);
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public void HideModel(bool showGrid)
        {
            root.SetActive(false);
            grid.SetActive(showGrid);
            if(!showGrid) ClearAccess();
            bool changed=false;
            for(int i=0;i<centers.Length;i++) changed|=Paint(i,access[i]);
            if(changed) mesh.colors32=colors;
        }

        bool Paint(int i,Cell cell)
        {
            var color=Palette[(int)cell];
            int start=i*12;
            var old=colors[start];
            if(old.r==color.r && old.g==color.g && old.b==color.b && old.a==color.a) return false;
            for(int j=0;j<8;j++) colors[start+j]=color;
            color.a=(byte)(cell==Cell.Floor?0:cell==Cell.Reserved?18:104);
            for(int j=8;j<12;j++) colors[start+j]=color;
            return true;
        }

        public void ClearAccess()=>System.Array.Clear(access,0,access.Length);

        // Highlight only cells touched by the reserved use area, never the route to it.
        public void MarkAccess(Bounds area,bool blocked,bool selected=true)
        {
            var cell=blocked?Cell.Blocked:selected?Cell.Access:Cell.Reserved;
            var min=(area.min-centers[0])/step+Vector3.one*.0004f;
            var max=(area.max-centers[0])/step-Vector3.one*.0004f;
            int x0=Mathf.Max(0,Mathf.FloorToInt(min.x+.5f)),x1=Mathf.Min(nx-1,Mathf.CeilToInt(max.x-.5f));
            int z0=Mathf.Max(0,Mathf.FloorToInt(min.z+.5f)),z1=Mathf.Min(nz-1,Mathf.CeilToInt(max.z-.5f));
            for(int z=z0;z<=z1;z++)
            for(int x=x0;x<=x1;x++)
            {
                int i=z*nx+x;
                if(access[i]<cell) access[i]=cell;
            }
        }

        public void Draw(Vector3 position,Quaternion rotation,Bounds reservation,bool invalid,List<Bounds> conflicts)
        {
            root.transform.SetPositionAndRotation(position,rotation);
            root.SetActive(true);
            ghost.SetColor("_Tint",invalid?new Color(1,.045f,.055f,.53f):new Color(1,1,1,.42f));
            bool changed=false;
            var min=reservation.min;
            var max=reservation.max;
            for(int i=0;i<centers.Length;i++)
            {
                var point=centers[i];
                bool inside=point.x>=min.x && point.x<=max.x && point.z>=min.z && point.z<=max.z;
                bool blocked=inside && invalid && conflicts.Count==0;
                if(inside) foreach(var area in conflicts)
                {
                    var delta=point-area.center;
                    if(Mathf.Abs(delta.x)<area.extents.x+step*.5f-.0001f && Mathf.Abs(delta.z)<area.extents.z+step*.5f-.0001f)
                    { blocked=true;break; }
                }
                var cell=access[i];
                if(inside && cell<Cell.Footprint) cell=Cell.Footprint;
                changed|=Paint(i,blocked?Cell.Blocked:cell);
            }
            if(changed) mesh.colors32=colors;
        }

        public void Dispose()
        {
            root.SetActive(false);
            grid.SetActive(false);
            Object.Destroy(grid);
            Object.Destroy(root);
            Object.Destroy(mesh);
            Object.Destroy(ghost);
            Object.Destroy(lines);
        }
    }
}
