using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

namespace Gilla.Rendering
{
    /// <summary>XR-safe full-screen PS1-era color and resolution treatment.</summary>
    public sealed class GillaPSXRetroRendererFeature : ScriptableRendererFeature
    {
        public static bool UIOverrideActive;
        [System.Serializable]
        public sealed class Settings
        {
            [Range(1f, 8f)] public float pixelScale = 6.5f;
            [Range(4f, 64f)] public float colorLevels = 8f;
            [Range(0f, 1f)] public float ditherStrength = 0.68f;
            [Range(0f, 0.2f)] public float scanlineStrength = 0.13f;
            [Range(0f, 0.15f)] public float affineWarpStrength = 0.075f;
            [Range(0f, 3f)] public float affineWarpSpeed = 1.2f;
        }

        [SerializeField] private Settings settings = new Settings();
        private Material material;
        private RetroPass pass;

        public override void Create()
        {
            Shader shader = Shader.Find("Hidden/Gilla/PSXRetroBlit");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogError("Gilla PSX Retro: shader is missing or unsupported on this graphics device. The effect will be skipped so the camera remains visible.");
                CoreUtils.Destroy(material);
                material = null;
                pass = null;
                return;
            }

            CoreUtils.Destroy(material);
            material = CoreUtils.CreateEngineMaterial(shader);
            if (material == null)
            {
                Debug.LogError("Gilla PSX Retro: material creation failed. The effect will be skipped.");
                pass = null;
                return;
            }

            pass = new RetroPass(material, settings)
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (UIOverrideActive || material == null || pass == null || renderingData.cameraData.cameraType != CameraType.Game)
                return;

            pass.UpdateSettings();
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
            pass = null;
        }

        private sealed class RetroPass : ScriptableRenderPass
        {
            private readonly Material material;
            private readonly Settings settings;

            public RetroPass(Material material, Settings settings)
            {
                this.material = material;
                this.settings = settings;
                requiresIntermediateTexture = true;
            }

            public void UpdateSettings()
            {
                material.SetFloat("_PixelScale", settings.pixelScale);
                material.SetFloat("_ColorLevels", settings.colorLevels);
                material.SetFloat("_DitherStrength", settings.ditherStrength);
                material.SetFloat("_ScanlineStrength", settings.scanlineStrength);
                material.SetFloat("_AffineWarpStrength", settings.affineWarpStrength);
                material.SetFloat("_AffineWarpSpeed", settings.affineWarpSpeed);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer)
                    return;

                TextureHandle source = resources.activeColorTexture;
                if (!source.IsValid())
                    return;

                TextureDesc destinationDesc = renderGraph.GetTextureDesc(source);
                destinationDesc.name = "Gilla PSX Retro Color";
                destinationDesc.clearBuffer = false;
                destinationDesc.depthBufferBits = 0;
                TextureHandle destination = renderGraph.CreateTexture(destinationDesc);

                var parameters = new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0);
                renderGraph.AddBlitPass(parameters, "Gilla PSX Retro");
                resources.cameraColor = destination;
            }
        }
    }
}