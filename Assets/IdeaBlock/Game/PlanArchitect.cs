using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using IdeaBlock.Core;

namespace IdeaBlock.Game
{
    /// <summary>
    /// Asks Claude to turn a typed plan into a tower. The request goes through the small server in /server, which holds
    /// the key. The reply streams in, so layers can go up while Claude is still writing.
    /// </summary>
    public sealed class PlanArchitect
    {
        public List<Layer> Layers { get; private set; } = new List<Layer>();
        public bool Done { get; private set; }
        /// <summary>Why there is no tower, in words for the player. Null if all went well.</summary>
        public string Problem { get; private set; }

        UnityWebRequest request;

        public IEnumerator Ask(string plan)
        {
            string server = JObject.Parse(Resources.Load<TextAsset>("ideablock-settings").text).Value<string>("towerServer").TrimEnd('/');
            var reply = new Reply(text => Layers = PlanReader.ReadLayers(text));
            byte[] body = Encoding.UTF8.GetBytes(new JObject { ["plan"] = plan }.ToString());
            using (request = new UnityWebRequest(server + "/tower", "POST", reply, new UploadHandlerRaw(body)))
            {
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 180;
                yield return request.SendWebRequest();
                if (Layers.Count < TowerRules.Layers) Problem = Explain(request);
            }
            request = null;
            Done = true;
        }

        public void Cancel() { if (request != null) request.Abort(); }

        static string Explain(UnityWebRequest r)
        {
            if (r.responseCode == 422) return "Claude would rather not build that one. Try a different plan.";
            if (r.responseCode == 429) return "Claude is busy. Wait a minute, then try again.";
            if (r.responseCode == 400) return "Type a little more about your plan first.";
            if (r.responseCode == 200) return "That tower came out crooked. Try again, or add a little more detail.";
            return "Claude can't be reached right now. The ready-made plans still work.";
        }

        /// <summary>Collects the reply as it arrives.</summary>
        sealed class Reply : DownloadHandlerScript
        {
            readonly Decoder utf8 = Encoding.UTF8.GetDecoder();
            readonly StringBuilder soFar = new StringBuilder();
            readonly Action<string> arrived;

            public Reply(Action<string> arrived) : base(new byte[4096]) { this.arrived = arrived; }

            protected override bool ReceiveData(byte[] data, int length)
            {
                var chars = new char[Encoding.UTF8.GetMaxCharCount(length)];
                int n = utf8.GetChars(data, 0, length, chars, 0);
                soFar.Append(chars, 0, n);
                // A layer can only have finished if a bracket closed.
                if (Array.IndexOf(chars, '}', 0, n) >= 0) arrived(soFar.ToString());
                return true;
            }
        }
    }

    /// <summary>Plans that need no internet: three ready-made ones, and the last one Claude built here.</summary>
    public static class PlanShelf
    {
        const string LastKey = "ideablock-last-tower";

        public static List<TowerPlan> ReadyMade() =>
            Resources.LoadAll<TextAsset>("Plans").OrderBy(a => a.name).Select(a => PlanReader.ReadSaved(a.text)).Where(p => p != null).ToList();

        public static TowerPlan Last() => PlayerPrefs.HasKey(LastKey) ? PlanReader.ReadSaved(PlayerPrefs.GetString(LastKey)) : null;

        public static void Remember(TowerPlan plan)
        {
            PlayerPrefs.SetString(LastKey, PlanReader.Write(plan));
            PlayerPrefs.Save();
        }
    }
}
