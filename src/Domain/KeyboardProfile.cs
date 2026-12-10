using System;
using System.Collections.Generic;

namespace AulaSocdSwitcher
{
    public class KeyboardProfile
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string UpdatedAt { get; set; }
        public string Connection { get; set; }
        public bool DefaultSocdEnabled { get; set; }

        public string LedEffectB64 { get; set; }
        public string GameModeB64 { get; set; }
        public string KeyMatrixB64 { get; set; }
        public string CustomLedB64 { get; set; }
        public string FnMatrixB64 { get; set; }
        public string MagneticRtB64 { get; set; }

        public LedLayerConfig LedLayers { get; set; }
        public List<SocdSlotEntry> SocdSlots { get; set; }

        public void Normalize()
        {
            if (string.IsNullOrEmpty(Id)) Id = "padrao";
            if (string.IsNullOrEmpty(Name)) Name = Id;
            if (LedLayers == null) LedLayers = LedLayerConfig.CreateDefaultStatic();
            LedLayers.NormalizeDefaults();
            if (SocdSlots == null) SocdSlots = new List<SocdSlotEntry>();
        }
    }

    // DTO apenas para leitura/migracao de perfis v1.x (normal.json / cs2.json)
    public class LegacyProfileSummary
    {
        public bool SocdEnabled { get; set; }
        public int LedMode { get; set; }
        public string Rgb { get; set; }
        public int Brightness { get; set; }
        public int ColorMode { get; set; }
    }

    public class LegacyProfileSnapshot
    {
        public string CapturedAt { get; set; }
        public string Connection { get; set; }
        public LegacyProfileSummary Summary { get; set; }
        public string LedEffectB64 { get; set; }
        public string GameModeB64 { get; set; }
        public string KeyMatrixB64 { get; set; }
        public string CustomLedB64 { get; set; }
        public string MagneticRtB64 { get; set; }
        public LedLayerConfig LedLayers { get; set; }
    }
}
