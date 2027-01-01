using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Experimental.Rendering;

namespace Oisiku.Boxes
{
    // One depth-tested silhouette per target, regardless of the number of parts.
    internal sealed class HoverOutline : ScriptableRenderPass
    {
        sealed class Data
        {
            internal List<MeshFilter> parts;
            internal Material material;
            internal TextureHandle mask;
        }
        readonly List<MeshFilter> parts=new();
        Material material;
        Camera camera;
        internal HoverOutline()
        {
            renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
            RenderPipelineManager.beginCameraRendering+=Enqueue;
        }
        void Enqueue(ScriptableRenderContext context,Camera cam)
        {
            if(cam!=camera || !material || parts.Count==0) return;
            cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }
        public void Draw(Camera view,Transform target,float width)
        {
            camera=view;
            parts.Clear();
            if(!view || !target || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            if(!material)
            {
                var shader=Resources.Load<Shader>("ShopHover");
                if(!shader || !shader.isSupported) return;
                material=CoreUtils.CreateEngineMaterial(shader);
            }
            material.SetFloat("_Thickness",width);
            bool wireRack=target.TryGetComponent<ShopFixture>(out var fixture) && fixture.IsShelf;
            target.GetComponentsInChildren(false,parts);
            for(int i=parts.Count-1;i>=0;i--)
            {
                var part=parts[i];
                if((wireRack && (part.name=="Wire" || part.name=="Crossbar")) ||
                    !part.sharedMesh || !part.TryGetComponent<MeshRenderer>(out var renderer) ||
                    !renderer.enabled || renderer.forceRenderingOff ||
                    (part.GetComponentInParent<CarryBox>() is CarryBox owner &&
                     target != owner.transform && !target.IsChildOf(owner.transform)))
                    parts.RemoveAt(i);
            }
        }

        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var resources=frame.Get<UniversalResourceData>();
            var desc=graph.GetTextureDesc(resources.activeColorTexture);
            desc.name="Shop focus mask";
            desc.format=GraphicsFormat.R8_UNorm;
            desc.clearBuffer=true;
            desc.clearColor=Color.black;
            var mask=graph.CreateTexture(desc);
            using(var builder=graph.AddRasterRenderPass<Data>("Shop focus silhouette",out var data))
            {
                data.parts=parts;
                data.material=material;
                builder.SetRenderAttachment(mask,0);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture,AccessFlags.Read);
                builder.SetRenderFunc(static (Data d,RasterGraphContext ctx)=>{
                    foreach(var part in d.parts)
                    {
                        if(!part || !part.sharedMesh) continue;
                        var mesh=part.sharedMesh;
                        for(int i=0;i<mesh.subMeshCount;i++)
                            ctx.cmd.DrawMesh(mesh,part.transform.localToWorldMatrix,d.material,i,0);
                    }
                });
            }
            using(var builder=graph.AddRasterRenderPass<Data>("Shop focus outline",out var data))
            {
                data.mask=mask;
                data.material=material;
                builder.UseTexture(mask);
                builder.SetRenderAttachment(resources.activeColorTexture,0,AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (Data d,RasterGraphContext ctx)=>
                    Blitter.BlitTexture(ctx.cmd,d.mask,new Vector4(1,1,0,0),d.material,1));
            }
        }
        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering-=Enqueue;
            CoreUtils.Destroy(material);
        }
    }
}
