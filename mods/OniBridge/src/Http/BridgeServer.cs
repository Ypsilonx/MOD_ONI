using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniBridge.Actions;
using OniBridge.Dispatch;
using OniBridge.Queries;

namespace OniBridge.Http
{
    /// <summary>
    /// HTTP server mostu: POST /v1/&lt;nástroj&gt; s JSON parametry a hlavičkou Authorization: Bearer &lt;token&gt;.
    /// Odpověď { ok, data } nebo { ok, error }. Běží mimo hlavní vlákno, hry se dotýká jen přes frontu.
    /// </summary>
    internal sealed class BridgeServer
    {
        private const string PathPrefix = "/v1/";
        private const long MaxBodyBytes = 64 * 1024;
        private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(10);

        /// <summary>Nástroje podle jména v URL. Nový dotaz se registruje tady.</summary>
        private static readonly Dictionary<string, Func<JObject, object>> Tools = new Dictionary<string, Func<JObject, object>>
        {
            ["game_status"] = StatusQuery.Run,
            ["check_placement"] = PlacementQuery.Run,
            ["colony_overview"] = ColonyQuery.Run,
            ["list_duplicants"] = DuplicantsQuery.Run,
            ["list_schedules"] = SchedulesQuery.Run,
            ["research_status"] = ResearchQuery.Run,
            ["map_region"] = MapQuery.Run,
            ["list_buildings"] = BuildingsQuery.List,
            ["building_info"] = BuildingsQuery.Info,
            ["networks"] = NetworksQuery.Run,
            ["screenshot"] = ScreenshotQuery.Run,
            ["list_zones"] = RoomsQuery.Zones,
            ["list_rooms"] = RoomsQuery.Rooms,
            ["room_types"] = RoomsQuery.Types,
            ["learn_skill"] = DuplicantActions.LearnSkill,
            ["set_job_priority"] = DuplicantActions.SetJobPriority,
            ["set_research"] = ColonyActions.SetResearch,
            ["set_schedule"] = ColonyActions.SetSchedule,
            ["show_plan"] = PlanQuery.Show,
            ["plan_status"] = PlanQuery.Status,
            ["clear_plan"] = PlanQuery.Clear,
            ["focus_camera"] = PlanQuery.Focus,
        };

        private readonly HttpListener listener = new HttpListener();
        private readonly string token;
        private readonly MainThreadQueue queue;

        /// <param name="port">Port na 127.0.0.1.</param>
        /// <param name="token">Token, který musí nést každý požadavek.</param>
        /// <param name="queue">Fronta na hlavní vlákno.</param>
        public BridgeServer(int port, string token, MainThreadQueue queue)
        {
            this.token = token;
            this.queue = queue;
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        }

        /// <summary>Otevře port a spustí přijímací vlákno.</summary>
        public void Start()
        {
            listener.Start();
            new Thread(AcceptLoop) { IsBackground = true, Name = "OniBridge" }.Start();
        }

        /// <summary>Zavře port, přijímací vlákno tím skončí.</summary>
        public void Stop() => listener.Close();

        /// <summary>Přijímá požadavky, dokud se server nezavře.</summary>
        private void AcceptLoop()
        {
            while (listener.IsListening)
            {
                HttpListenerContext context;
                try
                {
                    context = listener.GetContext();
                }
                catch (ObjectDisposedException)
                {
                    // Stop() při ukončení hry; IsListening přitom může ještě vracet true.
                    return;
                }
                catch (Exception) when (!listener.IsListening)
                {
                    return;
                }
                catch (HttpListenerException)
                {
                    continue;
                }
                ThreadPool.QueueUserWorkItem(_ => Handle(context));
            }
        }

        /// <summary>Vyřídí jeden požadavek a vždy odpoví JSONem.</summary>
        private void Handle(HttpListenerContext context)
        {
            int status = 200;
            object reply;
            try
            {
                reply = new { ok = true, data = Dispatch(context.Request, ref status) };
            }
            catch (BridgeException e)
            {
                if (status == 200)
                    status = 400;
                reply = new { ok = false, error = e.Message };
            }
            catch (Exception e)
            {
                status = 500;
                reply = new { ok = false, error = $"{e.GetType().Name}: {e.Message}" };
                Debug.LogWarning($"{OniBridgeMod.LogPrefix} Dotaz {context.Request.Url?.AbsolutePath} selhal: {e}");
            }

            try
            {
                byte[] body = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(reply));
                context.Response.StatusCode = status;
                context.Response.ContentType = "application/json; charset=utf-8";
                context.Response.ContentLength64 = body.Length;
                context.Response.OutputStream.Write(body, 0, body.Length);
                context.Response.Close();
            }
            catch (Exception)
            {
                // Klient mezitím zavřel spojení; není komu odpovědět.
                context.Response.Abort();
            }
        }

        /// <summary>Ověří požadavek a spustí nástroj na hlavním vlákně.</summary>
        /// <param name="status">HTTP stav pro případ chyby.</param>
        private object Dispatch(HttpListenerRequest request, ref int status)
        {
            // Prohlížeč posílá Origin: webová stránka se na most nesmí dostat.
            if (request.Headers["Origin"] != null)
            {
                status = 403;
                throw new BridgeException("Požadavky z prohlížeče nejsou povolené.");
            }
            if (request.Headers["Authorization"] != "Bearer " + token)
            {
                status = 401;
                throw new BridgeException("Chybí nebo nesedí token.");
            }
            string path = request.Url.AbsolutePath;
            if (request.HttpMethod != "POST" || !path.StartsWith(PathPrefix)
                || !Tools.TryGetValue(path.Substring(PathPrefix.Length), out var tool))
            {
                status = 404;
                throw new BridgeException($"Neznámý nástroj: {request.HttpMethod} {path}");
            }
            JObject args = ReadArgs(request);
            object result = queue.Run(() => tool(args), QueryTimeout);
            // Nástroj, který potřebuje dokončit snímek (screenshot), vrací úlohu; čeká se tady, ne na hlavním vlákně.
            if (!(result is Task<object> task))
                return result;
            if (Task.WaitAny(new Task[] { task }, QueryTimeout) < 0)
                throw new BridgeException("Hra nedokončila snímek včas (nejspíš je minimalizovaná).");
            return task.GetAwaiter().GetResult();
        }

        /// <summary>Načte JSON tělo; prázdné tělo = žádné parametry.</summary>
        private static JObject ReadArgs(HttpListenerRequest request)
        {
            if (request.ContentLength64 < 0 || request.ContentLength64 > MaxBodyBytes)
                throw new BridgeException("Tělo požadavku je příliš velké nebo nemá Content-Length.");
            using (var reader = new StreamReader(request.InputStream, Encoding.UTF8))
            {
                string text = reader.ReadToEnd();
                try
                {
                    return string.IsNullOrWhiteSpace(text) ? new JObject() : JObject.Parse(text);
                }
                catch (JsonException e)
                {
                    throw new BridgeException("Neplatný JSON: " + e.Message);
                }
            }
        }
    }
}
