using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Codely.Newtonsoft.Json;
using Codely.Newtonsoft.Json.Linq;
#if UNITY_2021_2_OR_NEWER
using UnityEditor.SceneManagement;
#else
using UnityEditor.Experimental.SceneManagement;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools
{
    internal static class ManageGameObject
    {
        private const int MaxPageSize = 100;
        private const int MaxWireResponseBytes = ResponseSizeCap.MaxResponseBytes;
        private const int OversizedNamePreviewChars = 64;
        private const int OversizedChunkSourceChars = 700;
        private const int OversizedChunkLineChars = 1500;

        private static readonly Dictionary<string, Func<JObject, object>> ActionHandlers =
            new Dictionary<string, Func<JObject, object>>
            {
                { "find", FindGameObjects },
            };

        public static object HandleCommand(JObject @params) => ActionRouter.Route(@params, ActionHandlers);

        private static object FindGameObjects(JObject @params)
        {
            string searchTerm = @params["searchTerm"]?.ToString();
            if (string.IsNullOrEmpty(searchTerm))
                return Response.Error("The searchTerm parameter is required.");

            string searchMethod = @params["searchMethod"]?.ToString() ?? "by_name";
            bool searchInactive = @params["searchInactive"]?.ToObject<bool>() ?? true;
            bool findAll = @params["findAll"]?.ToObject<bool>() ?? false;
            int offset = @params["offset"]?.ToObject<int>() ?? 0;
            int limit = @params["limit"]?.ToObject<int>() ?? MaxPageSize;
            IEnumerable<GameObject> objects = GetSearchRoots()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(searchInactive))
                .Select(transform => transform.gameObject)
                .Where(go => searchInactive || go.activeInHierarchy);

            List<GameObject> matches;
            switch (searchMethod)
            {
                case "by_id":
                    var match = long.TryParse(searchTerm, out long instanceId)
                        ? objects.FirstOrDefault(go => go.GetStableInstanceId() == instanceId)
                        : null;
                    matches = match == null ? new List<GameObject>() : new List<GameObject> { match };
                    break;
                case "by_name":
                    var namedObjects = objects.Where(go =>
                        go.name.IndexOf(searchTerm, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (findAll)
                    {
                        if (offset < 0)
                            return Response.Error("offset must be >= 0.");
                        if (limit < 1)
                            return Response.Error("limit must be >= 1.");
                        limit = Math.Min(limit, MaxPageSize);
                        return BuildPagedFindResponse(namedObjects.ToList(), offset, limit);
                    }

                    matches = namedObjects.Take(1).ToList();
                    break;
                default:
                    return Response.Error($"Unknown searchMethod '{searchMethod}'. Use by_name or by_id.");
            }

            if (matches.Count == 0)
                return Response.Success("No matching GameObjects found.", new List<object>());

            var results = matches.Select(GameObjectSerializer.GetGameObjectData).ToList();
            return Response.Success($"Found {results.Count} GameObject(s).", results);
        }

        private static object BuildPagedFindResponse(
            IList<GameObject> matches, int offset, int limit)
        {
            int totalCount = matches.Count;
            if (totalCount == 0)
                return Response.Success("No matching GameObjects found.", new List<object>());

            if (offset >= totalCount)
                return BuildPageResponse(totalCount, offset, new JArray());

            var results = new JArray();
            for (int index = offset;
                 index < totalCount && results.Count < limit;
                 index++)
            {
                GameObject match = matches[index];
                results.Add(JToken.FromObject(
                    GameObjectSerializer.GetGameObjectData(match)));

                JObject candidate = BuildPageResponse(totalCount, offset, results);
                string wire = SerializeWireResponse(candidate);
                if (Encoding.UTF8.GetByteCount(wire) <= MaxWireResponseBytes)
                    continue;

                results.RemoveAt(results.Count - 1);
                if (results.Count == 0)
                    return BuildOversizedResponse(match, offset, totalCount);
                break;
            }

            return BuildPageResponse(totalCount, offset, results);
        }

        private static string SerializeWireResponse(object innerResponse)
            => JsonConvert.SerializeObject(
                Response.Success("Command executed successfully", innerResponse));

        private static object BuildOversizedResponse(
            GameObject go, int offset, int totalCount)
        {
            JToken token = JToken.FromObject(
                GameObjectSerializer.GetGameObjectData(go));
            int serializedBytes = Encoding.UTF8.GetByteCount(
                token.ToString(Formatting.None));
            string rawJson = token.ToString(Formatting.Indented);
            string instanceId = go.FormatStableInstanceId() ?? "0";
            string rawFile = ResponseSizeCap.SaveResponseArchive(rawJson, "json");
            string chunksFile = SaveChunksArchive(rawJson, instanceId, serializedBytes);

            bool hasMore = offset + 1 < totalCount;
            int? nextOffset = hasMore ? offset + 1 : (int?)null;
            string message = rawFile != null || chunksFile != null
                ? "A GameObject is too large to inline; skipped. " +
                  "Full data saved to the response archive."
                : "A GameObject is too large to inline; skipped. " +
                  "Full data could not be saved.";
            if (hasMore)
                message += $" Use offset={nextOffset} to continue.";

            JObject response = JObject.FromObject(
                Response.Success(message, new JArray()));
            response["totalCount"] = totalCount;
            response["offset"] = offset;
            response["returnedCount"] = 0;
            response["truncated"] = hasMore;
            response["nextOffset"] = hasMore
                ? new JValue(nextOffset.Value)
                : JValue.CreateNull();
            response["oversized"] = new JObject
            {
                ["instanceID"] = instanceId,
                ["namePreview"] = PreviewName(go.name, OversizedNamePreviewChars),
                ["nameLength"] = (go.name ?? string.Empty).Length,
                ["serializedBytes"] = serializedBytes,
                ["fullResponseFile"] = rawFile != null
                    ? new JValue(rawFile)
                    : JValue.CreateNull(),
                ["fullResponseChunksFile"] = chunksFile != null
                    ? new JValue(chunksFile)
                    : JValue.CreateNull(),
            };
            return response;
        }

        private static string SaveChunksArchive(
            string rawJson, string instanceId, int serializedBytes)
        {
            List<string> chunks = SplitIntoLineSafeChunks(
                rawJson, OversizedChunkSourceChars, OversizedChunkLineChars);
            var archive = new JObject
            {
                ["version"] = 1,
                ["instanceID"] = instanceId,
                ["serializedBytes"] = serializedBytes,
                ["chunkCount"] = chunks.Count,
                ["jsonChunks"] = new JArray(chunks),
            };
            return ResponseSizeCap.SaveResponseArchive(
                archive.ToString(Formatting.Indented), "json");
        }

        private static List<string> SplitIntoLineSafeChunks(
            string text, int targetChars, int maxEncodedChars)
        {
            var chunks = new List<string>();
            int start = 0;
            while (start < text.Length)
            {
                int length = Math.Min(targetChars, text.Length - start);
                if (start + length < text.Length &&
                    char.IsHighSurrogate(text[start + length - 1]))
                    length--;

                string chunk = text.Substring(start, length);
                while (length > 1 &&
                       JsonConvert.SerializeObject(chunk).Length > maxEncodedChars)
                {
                    length = Math.Max(1, length / 2);
                    if (start + length < text.Length &&
                        char.IsHighSurrogate(text[start + length - 1]))
                        length--;
                    chunk = text.Substring(start, length);
                }

                if (length == 1 &&
                    start + 1 < text.Length &&
                    char.IsHighSurrogate(text[start]))
                    length = 2;

                chunks.Add(text.Substring(start, length));
                start += length;
            }
            return chunks;
        }

        private static string PreviewName(string name, int maxChars)
        {
            if (string.IsNullOrEmpty(name) || name.Length <= maxChars)
                return name ?? string.Empty;

            int cut = Math.Max(1, maxChars - 3);
            if (cut < name.Length && char.IsHighSurrogate(name[cut - 1]))
                cut--;
            return name.Substring(0, cut) + "...";
        }

        private static JObject BuildPageResponse(
            int totalCount, int offset, JArray results)
        {
            bool hasMore = offset + results.Count < totalCount;
            int? nextOffset = hasMore ? offset + results.Count : (int?)null;
            string message;

            if (results.Count == 0)
            {
                message = $"Found {totalCount} GameObject(s); offset {offset} is past the end.";
            }
            else if (hasMore)
            {
                message = $"Found {totalCount} GameObject(s); returning " +
                          $"{offset + 1}-{offset + results.Count}. " +
                          $"Use offset={nextOffset} to continue.";
            }
            else
            {
                message = $"Found {totalCount} GameObject(s).";
            }

            JObject response = JObject.FromObject(Response.Success(message, results));
            response["totalCount"] = totalCount;
            response["offset"] = offset;
            response["returnedCount"] = results.Count;
            response["truncated"] = hasMore;
            response["nextOffset"] = hasMore
                ? new JValue(nextOffset.Value)
                : JValue.CreateNull();
            return response;
        }

        private static IEnumerable<GameObject> GetSearchRoots()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && activeScene.isLoaded)
            {
                foreach (var root in activeScene.GetRootGameObjects())
                    yield return root;
            }

            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.scene.IsValid() && stage.scene.isLoaded && stage.scene != activeScene)
            {
                foreach (var root in stage.scene.GetRootGameObjects())
                    yield return root;
            }
        }
    }
}

