using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>
/// The record of a seat for the companion of a save: only what differs from the map of that save, compressed. The sites
/// and the armies are their JSON without each member that the map has too, and the ground is the change of each field.
/// A checksum of these bytes and of a mark of the map makes sure that the text is whole and belongs to the map. It covers
/// no form of a record of this build, so a new member changes nothing for an older save.
/// </summary>
internal static class SeatPack
{
    private const string ChecksumKind = "packed", SitesMember = "sites", ContactsMember = "contacts", PlaceMember = "place", NumberMember = "number";

    public static string Write(SeatScout scout)
    {
        SeatSightings record = scout.Sightings;
        JsonObject packed = ToJson(record with { Ground = [] });
        Reduce(packed, list: SitesMember, map: EntriesOf(scout.SitesOfMap()));
        Reduce(packed, list: ContactsMember, map: EntriesOf(scout.ContactsOfMap()));
        string text = packed.ToJsonString(SeatJson.LineOptions);
        using MemoryStream ground = new();
        for (int level = 0; level < record.Ground.Count; level++)
        {
            SeatGround.WriteAll(ground, fields: Change(scout.GroundOf(level), map: scout.GroundOfMap(level)));
        }

        using MemoryStream bytes = new();
        using (DeflateStream deflate = new(bytes, compressionLevel: CompressionLevel.Optimal, leaveOpen: true))
        using (BinaryWriter writer = new(deflate, encoding: Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(ChecksumOf(text, ground: ground.ToArray(), scout: scout));
            writer.Write(text);
            writer.Write(ground.ToArray());
        }

        return Convert.ToBase64String(bytes.ToArray());
    }

    /// <summary>The record of a packed text, or null when it does not fit the map.</summary>
    /// <param name="scout">A scout of the loaded map that saw nothing yet.</param>
    public static SeatSightings? Read(string text, SeatScout scout)
    {
        try
        {
            using DeflateStream deflate = new(new MemoryStream(Convert.FromBase64String(text)), mode: CompressionMode.Decompress);
            using BinaryReader reader = new(deflate, encoding: Encoding.UTF8);
            string checksum = reader.ReadString(), json = reader.ReadString();
            using MemoryStream ground = new();
            deflate.CopyTo(ground);

            // The checksum of an older build covers its own form of the record, which nothing can repeat now. The hash of the
            // save beside the record still ties the two together.
            if (checksum.Split('-') is [ChecksumKind, _] && checksum != ChecksumOf(json, ground: ground.ToArray(), scout: scout))
            {
                return null;
            }

            ground.Position = 0;
            JsonObject packed = JsonNode.Parse(json)!.AsObject();
            Complete(packed, list: SitesMember, map: EntriesOf(scout.SitesOfMap()));
            Complete(packed, list: ContactsMember, map: EntriesOf(scout.ContactsOfMap()));
            return packed.Deserialize<SeatSightings>(SeatJson.LineOptions)! with
            {
                Ground = [.. Enumerable.Range(0, count: scout.Map.MapContainer.LevelCount).Select(level => scout.GroundOfMap(level))
                    .Select(map => SeatGround.ToText(Change(SeatGround.ReadAll(ground, count: map.Length), map: map)))],
            };
        }
        catch (Exception error) when (error is FormatException or IOException or InvalidDataException or JsonException)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            return null;
        }
    }

    private static JsonObject ToJson<T>(T value) => JsonSerializer.SerializeToNode(value, options: SeatJson.LineOptions)!.AsObject();

    private static Dictionary<string, JsonObject> EntriesOf<T>(IReadOnlyDictionary<MapCoordinate, T> items)
        => items.ToDictionary(static item => ToJson(item.Key).ToJsonString(SeatJson.LineOptions), elementSelector: static item => ToJson(item.Value));

    private static void Reduce(JsonObject record, string list, Dictionary<string, JsonObject> map)
    {
        foreach (JsonNode? item in record[list]!.AsArray())
        {
            JsonObject entry = item!.AsObject();
            if (!map.TryGetValue(KeyOf(entry), out JsonObject? known))
            {
                continue;
            }

            foreach ((string member, JsonNode? value) in known)
            {
                if (member is not (PlaceMember or NumberMember) && JsonNode.DeepEquals(value, entry[member]))
                {
                    _ = entry.Remove(member);
                }
            }
        }
    }

    private static void Complete(JsonObject record, string list, Dictionary<string, JsonObject> map)
    {
        foreach (JsonNode? item in record[list]!.AsArray())
        {
            JsonObject entry = item!.AsObject();
            if (map.TryGetValue(KeyOf(entry), out JsonObject? known))
            {
                foreach ((string member, JsonNode? value) in known)
                {
                    _ = entry.TryAdd(member, value: value?.DeepClone());
                }
            }
        }
    }

    private static string KeyOf(JsonObject entry) => entry[PlaceMember]!.ToJsonString(SeatJson.LineOptions);

    private static SeatGround[] Change(ReadOnlySpan<SeatGround> ground, ReadOnlySpan<SeatGround> map)
    {
        SeatGround[] change = new SeatGround[ground.Length];
        for (int i = 0; i < change.Length; i++)
        {
            change[i] = ground[i].Against(map[i]);
        }

        return change;
    }

    // The map gives back what the record leaves out: the sites, the armies and the ground. Their owners and places are its mark.
    private static string ChecksumOf(string json, byte[] ground, SeatScout scout)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(json));
        hash.AppendData(ground);
        IEnumerable<string> owners = scout.SitesOfMap().OrderBy(static site => OrderOf(site.Key)).Select(static site => SeatView.Line($"{SeatView.PlaceText(site.Key)} {site.Value.Owner}\n"))
            .Concat(scout.ContactsOfMap().OrderBy(static contact => OrderOf(contact.Key)).Select(static contact => SeatView.Line($"{SeatView.PlaceText(contact.Key)} {contact.Value.Player} {contact.Value.Units.Count}\n")));
        hash.AppendData(Encoding.UTF8.GetBytes(string.Concat(owners)));
        using MemoryStream map = new();
        for (int level = 0; level < scout.Map.MapContainer.LevelCount; level++)
        {
            SeatGround.WriteAll(map, fields: scout.GroundOfMap(level));
        }

        hash.AppendData(map.ToArray());
        return $"{ChecksumKind}-{Convert.ToHexStringLower(hash.GetHashAndReset())}";

        static (int MapLevel, int Y, int X) OrderOf(MapCoordinate place) => (place.MapLevel, place.Y, place.X);
    }
}
