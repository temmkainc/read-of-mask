using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Draws every switched-on Outline (the highlight on what the player looks at) as a line round the
/// object's whole shape, in the Outline's colour and width, over everything - as QuickOutline did -
/// except where something well in front of the object (a person, a pillar) covers the line: there
/// it goes behind. Nothing cuts into the shape itself, so the line is always the object's outline.
/// (A door's leaves should fit its doorway, then: the line goes round the leaves.)
///
/// Works by itself for the main camera (no renderer feature to set up): the object's visible pixels
/// go into a mask, which is widened by the outline's width into a line round it.
/// </summary>
public static class ScreenOutlines
{
    private static readonly List<Outline> Active = new List<Outline>();
    private static OutlinePass _pass;

    public static void Add(Outline outline)
    {
        if (outline != null && !Active.Contains(outline))
            Active.Add(outline);
    }

    public static void Remove(Outline outline) => Active.Remove(outline);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        Active.Clear();
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
    }

    private static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (Active.Count == 0 || camera.cameraType != CameraType.Game || !camera.CompareTag("MainCamera"))
            return;
        var data = camera.GetUniversalAdditionalCameraData();
        if (data == null || data.renderType != CameraRenderType.Base || data.scriptableRenderer == null)
            return;

        _pass ??= new OutlinePass();
        if (_pass.Ready)
            data.scriptableRenderer.EnqueuePass(_pass);
    }

    // colour packed into one number a half float holds exactly: 4 bits red, 4 green, 3 blue
    private static float Encode(Color c) =>
        Mathf.Round(Mathf.Clamp01(c.r) * 15f) * 128f + Mathf.Round(Mathf.Clamp01(c.g) * 15f) * 8f + Mathf.Round(Mathf.Clamp01(c.b) * 7f);

    private struct Draw
    {
        public Renderer Renderer;
        public int Submeshes;
        public float Code;
        public float Width;     // pixels
    }

    private class MaskData
    {
        public List<Draw> Draws;
        public Material Material;
        public TextureHandle Depth;
    }

    private class SpreadData
    {
        public Material Material;
        public TextureHandle Source;
        public TextureHandle Depth;
        public int Pass;
        public float Reach;
        public Vector4 Size;
    }

    private class OutlinePass : ScriptableRenderPass
    {
        private const float MaxWidth = 48f;     // pixels

        private static readonly int SceneDepthId = Shader.PropertyToID("_OutlineSceneDepth");
        private static readonly int CodeId = Shader.PropertyToID("_OutlineCode");
        private static readonly int WidthId = Shader.PropertyToID("_OutlineWidthPx");
        private static readonly int ReachId = Shader.PropertyToID("_OutlineReach");
        private static readonly int SizeId = Shader.PropertyToID("_OutlineSize");

        private readonly Material _material;
        private readonly List<Draw> _draws = new List<Draw>();

        public bool Ready => _material != null;

        public OutlinePass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            var shader = Resources.Load<Shader>("ScreenOutline");
            if (shader != null && shader.isSupported)
                _material = CoreUtils.CreateEngineMaterial(shader);
            else
                Debug.LogWarning("[ScreenOutlines] The ScreenOutline shader is missing or not supported - no outlines.");
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var cameraData = frameData.Get<UniversalCameraData>();
            if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid())
                return;

            // Outline widths are thousandths of the view's height through the lens (as QuickOutline had them)
            var target = cameraData.cameraTargetDescriptor;
            float pixelsPerUnit = target.height / (2000f * Mathf.Tan(cameraData.camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
            float reach = Collect(pixelsPerUnit);
            if (_draws.Count == 0)
                return;

            var desc = new TextureDesc(target.width, target.height)
            {
                format = GraphicsFormat.R32G32B32A32_SFloat,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                msaaSamples = MSAASamples.None,
                clearBuffer = true,
                clearColor = Color.clear,
                name = "_OutlineMask",
            };
            TextureHandle mask = renderGraph.CreateTexture(desc);
            desc.name = "_OutlineRows";
            desc.clearBuffer = false;
            TextureHandle rows = renderGraph.CreateTexture(desc);
            TextureHandle maskDepth = renderGraph.CreateTexture(new TextureDesc(target.width, target.height)
            {
                depthBufferBits = DepthBits.Depth32,
                msaaSamples = MSAASamples.None,
                clearBuffer = true,
                name = "_OutlineMaskDepth",
            });

            // 1. the outlined objects' whole shapes, with their nearest surface's depth: (colour and width, depth, -, 1)
            using (var builder = renderGraph.AddRasterRenderPass<MaskData>("Screen Outline Mask", out var data))
            {
                data.Draws = _draws;
                data.Material = _material;
                data.Depth = resources.cameraDepthTexture;
                builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(maskDepth, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (MaskData d, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(SceneDepthId, d.Depth);
                    // first their nearest surface, then that surface alone into the mask
                    for (int pass = 0; pass < 2; pass++)
                        foreach (var draw in d.Draws)
                        {
                            if (draw.Renderer == null)
                                continue;
                            context.cmd.SetGlobalFloat(CodeId, draw.Code);
                            context.cmd.SetGlobalFloat(WidthId, draw.Width);
                            for (int s = 0; s < draw.Submeshes; s++)
                                context.cmd.DrawRenderer(draw.Renderer, d.Material, s, pass);
                        }
                });
            }

            // 2. along each row: how far to the nearest of those pixels
            var size = new Vector4(target.width, target.height, 0f, 0f);
            Spread(renderGraph, mask, rows, resources.cameraDepthTexture, 2, reach, size, "Screen Outline Rows");
            // 3. down each column, giving the true distance: the line where it's within the width
            Spread(renderGraph, rows, resources.activeColorTexture, resources.cameraDepthTexture, 3, reach, size, "Screen Outline");
        }

        private void Spread(RenderGraph renderGraph, TextureHandle source, TextureHandle destination, TextureHandle depth, int pass, float reach, Vector4 size, string name)
        {
            using (var builder = renderGraph.AddRasterRenderPass<SpreadData>(name, out var data))
            {
                data.Material = _material;
                data.Source = source;
                data.Depth = depth;
                data.Pass = pass;
                data.Reach = reach;
                data.Size = size;
                builder.UseTexture(source, AccessFlags.Read);
                builder.UseTexture(depth, AccessFlags.Read);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderAttachment(destination, 0, pass == 3 ? AccessFlags.ReadWrite : AccessFlags.Write);
                builder.SetRenderFunc(static (SpreadData d, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(SceneDepthId, d.Depth);
                    d.Material.SetFloat(ReachId, d.Reach);
                    d.Material.SetVector(SizeId, d.Size);
                    Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, d.Pass);
                });
            }
        }

        // what to draw this frame; returns how far the widest line reaches, in pixels
        private float Collect(float pixelsPerUnit)
        {
            _draws.Clear();
            float widest = 0f;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var outline = Active[i];
                if (outline == null)
                {
                    Active.RemoveAt(i);
                    continue;
                }
                if (!outline.isActiveAndEnabled)
                    continue;

                float width = Mathf.Clamp(outline.OutlineWidth * pixelsPerUnit, 1f, MaxWidth);
                float code = Encode(outline.OutlineColor);
                foreach (var renderer in outline.Renderers)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.forceRenderingOff)
                        continue;
                    int submeshes = SubmeshCount(renderer);
                    if (submeshes == 0)
                        continue;
                    _draws.Add(new Draw { Renderer = renderer, Submeshes = submeshes, Code = code, Width = width });
                    widest = Mathf.Max(widest, width);
                }
            }
            return Mathf.Ceil(widest) + 1f;
        }

        private static int SubmeshCount(Renderer renderer)
        {
            switch (renderer)
            {
                case SpriteRenderer _:
                    return 1;
                case SkinnedMeshRenderer skinned:
                    return skinned.sharedMesh != null ? skinned.sharedMesh.subMeshCount : 0;
                case MeshRenderer _:
                    return renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null
                        ? filter.sharedMesh.subMeshCount
                        : 0;
                default:
                    return 0;
            }
        }
    }
}
