using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Oisiku.Boxes
{
    public sealed partial class ShopStaff
    {
        [Header("매장 바닥 청소")]
        [Min(1)] public float dustInterval=60f;
        [Range(0,1)] public float litterChance=.25f;
        [Min(.1f)] public float sweepSeconds=2f;
        [Min(1)] public int messLimit=16;

        internal enum MessKind { Dust, Wrapper, Spill }
        internal sealed class Mess
        {
            public Transform model;
            public StoreWorker cleaner;
            public Vector3 Position => model.position;
        }
        internal readonly List<Mess> messes=new();
        int dustDay;
        float lastDust;

        void TickDust()
        {
            if(!desk.open) return;
            if(dustDay!=desk.day.Day){dustDay=desk.day.Day;lastDust=0;}
            if(desk.day.Elapsed-lastDust<dustInterval) return;
            lastDust=desk.day.Elapsed;
            var displays=desk.shelfRoot.GetComponentsInChildren<DisplaySlot>();
            var point=desk.first;
            if(displays.Length>0)
            {
                var display=displays[Random.Range(0,displays.Length)];
                if(display.visitPoint) point=display.visitPoint;
            }
            if(point) DropMess(point.position,MessKind.Dust);
        }

        internal void DropMess(Vector3 origin,MessKind kind)
        {
            if(messes.Count>=messLimit || !desk.entrance) return;
            origin.y=0;
            if(!NavMesh.SamplePosition(desk.entrance.position,out var entry,1f,NavMesh.AllAreas)) return;
            var path=new NavMeshPath();
            float angle=Random.Range(0,360f);
            for(int i=0;i<12;i++)
            {
                var offset=Quaternion.Euler(0,angle+i*137.5f,0)*Vector3.forward*(.45f+i*.09f);
                if(!NavMesh.SamplePosition(origin+offset,out var hit,.38f,NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y)>.18f) continue;
                var pos=hit.position;
                pos.y=.012f; // The shop floor surface is at world y=0, below the baked mesh.
                if(messes.Exists(m=>(m.Position-pos).sqrMagnitude<.45f)) continue;
                if(!NavMesh.CalculatePath(entry.position,hit.position,NavMesh.AllAreas,path) ||
                    path.status!=NavMeshPathStatus.PathComplete) continue;
                var model=new GameObject(kind switch {
                    MessKind.Dust=>"바닥 먼지", MessKind.Spill=>"쏟은 음료", _=>"버린 포장지"
                }).transform;
                model.SetPositionAndRotation(pos,Quaternion.Euler(0,angle,0));
                model.SetParent(transform,true);
                var mess=new Mess{model=model};
                messes.Add(mess);
                DrawMess(model,kind);
                // 추가: 과제E — 청소필요/청소중 상태를 보여주는 임시 비주얼 아이콘(플레이스홀더).
                MessIconIndicator.Create(model,mess);
                return;
            }
        }

        // Decorative pieces must never obstruct the aisle, physics raycasts or a NavMesh rebuild.
        void Part(Transform parent,PrimitiveType shape,Vector3 pos,Vector3 size,Color color,float tilt=0)
        {
            var obj=GameObject.CreatePrimitive(shape);
            obj.GetComponent<Collider>().enabled=false;
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition=pos;
            obj.transform.localScale=size;
            obj.transform.localRotation=Quaternion.Euler(0,0,tilt);
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_Color",color);
            tint.SetColor("_BaseColor",color);
            var renderer=obj.GetComponent<Renderer>();
            var supplies=desk.GetComponent<SupplyPhone>();
            if(supplies && supplies.carton) renderer.sharedMaterial=supplies.carton;
            renderer.SetPropertyBlock(tint);
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        internal Transform CreateBroom()
        {
            var broom=new GameObject("청소 빗자루").transform;
            Part(broom,PrimitiveType.Cube,new Vector3(0,.045f,0),new Vector3(.32f,.085f,.085f),new Color(.77f,.52f,.24f));
            Part(broom,PrimitiveType.Cube,new Vector3(0,.1f,0),new Vector3(.32f,.04f,.09f),new Color(.13f,.37f,.29f));
            Part(broom,PrimitiveType.Cylinder,new Vector3(0,.67f,0),new Vector3(.035f,.56f,.035f),new Color(.59f,.33f,.14f));
            return broom;
        }
        void DrawMess(Transform model,MessKind kind)
        {
            if(kind==MessKind.Wrapper)
            {
                var paper=new Color(1,.92f,.72f);
                Part(model,PrimitiveType.Cube,new Vector3(0,.028f,0),new Vector3(.21f,.01f,.16f),paper,12);
                Part(model,PrimitiveType.Cube,new Vector3(.15f,.033f,0),new Vector3(.11f,.01f,.16f),paper,-19);
                Part(model,PrimitiveType.Cube,new Vector3(0,.036f,0),new Vector3(.06f,.01f,.16f),new Color(.9f,.22f,.12f),12);
                return;
            }
            bool spill=kind==MessKind.Spill;
            var color=spill?new Color(.49f,.16f,.06f):new Color(.32f,.28f,.22f);
            for(int i=0;i<8;i++)
            {
                float r=i==0?.32f:.05f+.017f*(i%4);
                var offset=Quaternion.Euler(0,i*137.5f,0)*Vector3.forward*(i==0?0:.12f+.022f*i);
                Part(model,PrimitiveType.Sphere,offset,new Vector3(r,spill?.016f:.045f,r*.75f),color);
            }
            if(spill)
                Part(model,PrimitiveType.Cylinder,new Vector3(.14f,.055f,0),new Vector3(.12f,.09f,.12f),Color.white,90);
        }

        internal void Clean(Mess mess)
        {
            if(messes.Remove(mess)) Destroy(mess.model.gameObject);
        }
        internal Mess AtFloor(Vector3 point)
        {
            if(Mathf.Abs(point.y)>.1f) return null;
            foreach(var mess in messes)
                if(!mess.cleaner && (mess.Position-point).sqrMagnitude<.16f) return mess;
            return null;
        }
    }
}
