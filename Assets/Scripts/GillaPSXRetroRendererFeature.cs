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
        [System.Serializable]
        public sealed class Settings
        {
            [Range(1f, 4f)] public float pixelScale = 3.5f;
            [Range(8f, 64f)] public float colorLevels = 16f;
            [Range(0f, 1f)] public float ditherStrength = 0.3f;
            [Range(0f, 0.15f)] public float scanlineStrength = 0.045f;
        }

        [SerializeField] private Settings settings = new Settings();
        private Material material;
        private RetroPass pass;

        public override void Create()
        {
            Shader shader = Shader.Find("Hidden/Gilla/PSXRetroBlit");
            if (shader == null)
            {
                Debug.LogError("Gilla PSX Retro: Hidden/Gilla/PSXRetroBlit shader was not found.");
                return;
            }

            CoreUtils.Destroy(material);
            material = CoreUtils.CreateEngineMaterial(shader);
            pass = new RetroPass(material, settings)
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || pass == null || renderingData.cameraData.cameraType != CameraType.Game)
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
                // Quest may otherwise render directly to the backbuffer, which this
                // RenderGraph blit cannot sample. Force an intermediate camera color.
                requiresIntermediateTexture = true;
            }

            public void UpdateSettings()
            {
                material.SetFloat("_PixelScale", settings.pixelScale);
                material.SetFloat("_ColorLevels", settings.colorLevels);
                material.SetFloat("_DitherStrength", settings.ditherStrength);
                material.SetFloat("_ScanlineStrength", settings.scanlineStrength);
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
                TextureHandle destination = renderGraph.CreateTexture(destinationDesc);

                var parameters = new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0);
                renderGraph.AddBlitPass(parameters, "Gilla PSX Retro");
                resources.cameraColor = destination;
            }
        }
    }
}
