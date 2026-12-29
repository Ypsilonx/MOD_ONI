using System;
using System.Collections;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using OniBridge.UI;
using UnityEngine;

namespace OniBridge.Queries
{
    /// <summary>Nástroj screenshot: to, co má hráč právě na obrazovce hry, jako JPG. Nic neukládá na disk.</summary>
    internal static class ScreenshotQuery
    {
        /// <summary>Delší snímky se zmenší na tuto šířku, ať je odpověď malá, ale text čitelný.</summary>
        private const int MaxWidth = 1600;
        private const int JpgQuality = 80;

        /// <summary>Vrátí úlohu, která skončí na konci snímku: dřív ještě není nakreslené rozhraní.</summary>
        public static object Run(JObject args)
        {
            ColonyGuard.Require();
            var result = new TaskCompletionSource<object>();
            PlanOverlay.Current.StartCoroutine(Capture(result));
            return result.Task;
        }

        private static IEnumerator Capture(TaskCompletionSource<object> result)
        {
            yield return new WaitForEndOfFrame();
            Texture2D full = null;
            Texture2D small = null;
            try
            {
                full = ScreenCapture.CaptureScreenshotAsTexture();
                small = full.width > MaxWidth ? Shrink(full, MaxWidth) : null;
                var image = small ?? full;
                result.SetResult(new
                {
                    width = image.width,
                    height = image.height,
                    jpg_base64 = Convert.ToBase64String(image.EncodeToJPG(JpgQuality)),
                });
            }
            catch (Exception e)
            {
                result.SetException(e);
            }
            finally
            {
                UnityEngine.Object.Destroy(full);
                UnityEngine.Object.Destroy(small);
            }
        }

        /// <summary>Zmenší obrázek přes grafickou kartu; volající výsledek zničí.</summary>
        private static Texture2D Shrink(Texture2D source, int width)
        {
            int height = Mathf.RoundToInt((float)source.height * width / source.width);
            var target = RenderTexture.GetTemporary(width, height, 0);
            var before = RenderTexture.active;
            try
            {
                source.filterMode = FilterMode.Bilinear;
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var small = new Texture2D(width, height, TextureFormat.RGB24, false);
                small.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                small.Apply();
                return small;
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
