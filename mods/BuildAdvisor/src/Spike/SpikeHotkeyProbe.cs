using System;
using UnityEngine;

namespace BuildAdvisor.Spike
{
    /// <summary>
    /// Spike (task 1): ověří, že v Unity 6 buildu hry funguje legacy Input (zkratka Ctrl+Shift+B)
    /// a IMGUI (OnGUI okno). Zkratka zároveň zopakuje výpis, kdy už je naplněný inventář.
    /// Dočasné – nahradí AdvisorWindow v tasku 4.
    /// </summary>
    public class SpikeHotkeyProbe : MonoBehaviour
    {
        private bool visible;
        private bool inputFailed;

        /// <summary>Každý snímek kontroluje zkratku; selhání legacy Input zaloguje jen jednou.</summary>
        private void Update()
        {
            if (inputFailed)
                return;
            try
            {
                bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (ctrl && shift && Input.GetKeyDown(KeyCode.B))
                {
                    visible = !visible;
                    Debug.Log($"{BuildAdvisorMod.LogPrefix} zkratka Ctrl+Shift+B, okno={visible}");
                    SpikeDump.Run("zkratka");
                }
            }
            catch (Exception ex)
            {
                inputFailed = true;
                Debug.LogWarning($"{BuildAdvisorMod.LogPrefix} legacy Input nefunguje: {ex.Message}");
            }
        }

        /// <summary>Jednoduché IMGUI okno, jen aby bylo vidět, že OnGUI se vykresluje.</summary>
        private void OnGUI()
        {
            if (visible)
                GUI.Box(new Rect(100, 100, 360, 60), "BuildAdvisor spike – IMGUI funguje\nCtrl+Shift+B zavře");
        }
    }
}
