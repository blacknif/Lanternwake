using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System;
using UnityEngine.Rendering.RendererUtils;
using System.Collections.Generic;




#if OCCA_URP_17_OR_NEWER
using UnityEngine.Rendering.RenderGraphModule;
#endif

namespace OccaSoftware.MotionBlur.Runtime
{
    internal class MotionBlurMaskRenderPass : ScriptableRenderPass
    {

        RTHandle motionBlurMask;
        string motionBlurMaskTargetId = "os_MotionBlurMask";

        BetterMotionBlur motionBlur;
        private const string profilerTag = "[Motion Blur] Mask Pass";

        internal RTHandle MaskTexture => motionBlurMask;

#if OCCA_URP_17_OR_NEWER
        internal TextureHandle RenderGraphMaskTexture { get; private set; }
#endif

        static readonly ShaderTagId[] shaderTagIds =
        {
            new ShaderTagId("DepthOnly"),
            new ShaderTagId("DepthNormals"),
            new ShaderTagId("SRPDefaultUnlit"),
            new ShaderTagId("UniversalForward"),
        };

        public void Setup(BetterMotionBlur motionBlur)
        {
            this.motionBlur = motionBlur;
        }

        public void Dispose()
        {
            motionBlurMask?.Release();
            motionBlurMask = null;
        }

        RenderStateBlock renderStateBlock;


#if OCCA_URP_17_OR_NEWER
        public class PassData
        {
            public RendererListHandle RendererListHandle;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            RenderGraphMaskTexture = TextureHandle.nullHandle;
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            ConfigurePass(cameraData.cameraTargetDescriptor);

            TextureHandle depth = resourceData.activeDepthTexture;
            if (!depth.IsValid())
                return;

            RendererListDesc rendererListDesc = new RendererListDesc(
                shaderTagIds,
                renderingData.cullResults,
                cameraData.camera
            )
            {
                sortingCriteria = cameraData.defaultOpaqueSortFlags,
                renderQueueRange = RenderQueueRange.all,
                layerMask = motionBlur.layerMask.value,
                stateBlock = renderStateBlock,
            };
            RendererListHandle rendererList = renderGraph.CreateRendererList(rendererListDesc);
            if (!rendererList.IsValid())
                return;

            TextureHandle mask = renderGraph.ImportTexture(motionBlurMask);
            RenderGraphMaskTexture = mask;
            using var builder = renderGraph.AddRasterRenderPass<PassData>(profilerTag, out var passData);
            passData.RendererListHandle = rendererList;
            builder.UseRendererList(rendererList);
            builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
            builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
            builder.SetRenderFunc(
              static (PassData data, RasterGraphContext context) =>
              {
                  context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.black, 1f, 0);
                  context.cmd.DrawRendererList(data.RendererListHandle);
              }
            );
        }
#endif

#if !OCCA_URP_17_4_OR_NEWER
#if OCCA_URP_17_OR_NEWER
        [Obsolete]
#endif
        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            ConfigurePass(renderingData.cameraData.cameraTargetDescriptor);
            ConfigureTarget(
              motionBlurMask,
              renderingData.cameraData.renderer.cameraDepthTargetHandle
            );
            ConfigureClear(ClearFlag.Color, Color.black);
        }
#endif

        public RenderTextureDescriptor ConfigurePass(RenderTextureDescriptor cameraTextureDescriptor)
        {
            RenderTextureDescriptor descriptor = cameraTextureDescriptor;
            descriptor.depthBufferBits = 0;
            //descriptor.enableRandomWrite = true;
            descriptor.msaaSamples = cameraTextureDescriptor.msaaSamples;
            descriptor.sRGB = false;

            descriptor.width = Mathf.Max(1, descriptor.width);
            descriptor.height = Mathf.Max(1, descriptor.height);
            descriptor.colorFormat = RenderTextureFormat.RFloat;
            RenderingUtilsHelper.ReAllocateIfNeeded(
              ref motionBlurMask,
              descriptor,
              name: motionBlurMaskTargetId
            );

            renderStateBlock = new RenderStateBlock(RenderStateMask.Depth)
            {
                depthState = new DepthState(false, CompareFunction.LessEqual)
            };
            return descriptor;
        }

#if !OCCA_URP_17_4_OR_NEWER
#if OCCA_URP_17_OR_NEWER
        [Obsolete]
#endif
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            Profiler.BeginSample(profilerTag);
            CommandBuffer cmd = CommandBufferPool.Get(profilerTag);

            SortingCriteria sortingCriteria = renderingData.cameraData.defaultOpaqueSortFlags;
            DrawingSettings drawingSettings = CreateDrawingSettings(
              shaderTagIds[0],
              ref renderingData,
              sortingCriteria
            );

            //Fallbacks
            for (int i = 1; i < shaderTagIds.Length; i++)
            {
                drawingSettings.SetShaderPassName(i, shaderTagIds[i]);
            }

            FilteringSettings filteringSettings = new FilteringSettings(
              RenderQueueRange.all,
              motionBlur.layerMask.value
            );
            context.DrawRenderers(
              renderingData.cullResults,
              ref drawingSettings,
              ref filteringSettings,
              ref renderStateBlock
            );
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            CommandBufferPool.Release(cmd);
            Profiler.EndSample();
        }
#endif

        public void ExecutePass(CommandBuffer cmd, RTHandle source)
        {

        }
    }
}
