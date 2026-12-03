using System;

using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace AttributesLib.PlayerStats
{
    internal sealed class DarkvisionRenderer(ICoreClientAPI clientAPI) : IRenderer
    {
        private const string STRENGTH_UNIFORM = PlayerStatCodes.DARKVISION_STRENGTH;
        private float _currentStrength;

        public double RenderOrder => 0.5;
        public int RenderRange => int.MaxValue;

        public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
        {
            EntityPlayer? player = clientAPI.World.Player?.Entity;
            float targetStrength = 0.0f;

            if (player is not null)
            {
                targetStrength = Math.Clamp(
                    player.Stats.GetBlended(PlayerStatCodes.DARKVISION_STRENGTH) - 1.0f, 0.0f, 1.0f);
            }

            float fadeSeconds = targetStrength > _currentStrength ? 2.0f : 0.6f;
            float blend = 1.0f - MathF.Exp(-deltaTime / fadeSeconds);
            _currentStrength += (targetStrength - _currentStrength) * blend;

            IShaderProgram? shader = clientAPI.Shader.GetProgram((int)EnumShaderProgram.Chunkopaque);
            if (shader is null || shader.LoadError || !shader.HasUniform(STRENGTH_UNIFORM))
            {
                return;
            }

            IShaderProgram? activeShader = clientAPI.Render.CurrentActiveShader;
            if (ReferenceEquals(activeShader, shader))
            {
                shader.Uniform(STRENGTH_UNIFORM, _currentStrength);
            }
            else if (activeShader is null)
            {
                shader.Use();
                try
                {
                    shader.Uniform(STRENGTH_UNIFORM, _currentStrength);
                }
                finally
                {
                    shader.Stop();
                }
            }
        }

        public void Dispose() => clientAPI.Event.UnregisterRenderer(this, EnumRenderStage.Before);
    }
}
