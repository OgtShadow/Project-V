using System.Text.Json;
using System.Text.Json.Nodes;
using ProjectV.Contracts;
using ProjectV.Core.Storage;

namespace ProjectV.Core.Guard;

public sealed record Grant(string Id, string Tool, string Scope, DateTimeOffset GrantedAt);

/// <summary>Standing grants given by the user. There is no tool for this, so the model cannot add one.</summary>
public sealed class GrantStore(Database database, TimeProvider time)
{
    public void Add(string tool, string scope)
    {
        if (!Covers(tool, scope))
        {
            database.Execute("""INSERT INTO "grant" (id, tool, scope, granted_at) VALUES ($id, $tool, $scope, $at)""",
                ("$id", Guid.CreateVersion7().ToString()), ("$tool", tool), ("$scope", scope), ("$at", time.GetUtcNow().ToString("O")));
        }
    }

    public bool Covers(string tool, string scope) => Active().Any(g => g.Tool == tool && g.Scope == scope);

    public IReadOnlyList<Grant> Active() =>
        database.Query("""SELECT * FROM "grant" WHERE revoked_at IS NULL ORDER BY granted_at""",
            r => new Grant((string)r["id"], (string)r["tool"], (string)r["scope"], DateTimeOffset.Parse((string)r["granted_at"])));

    public bool Revoke(string id) =>
        database.Execute("""UPDATE "grant" SET revoked_at = $at WHERE id = $id AND revoked_at IS NULL""",
            ("$id", id), ("$at", time.GetUtcNow().ToString("O"))) == 1;

    /// <summary>The part of a call that a standing grant is limited to, in a form that does not depend on argument order.</summary>
    public static string ScopeOf(ToolManifest tool, IReadOnlyDictionary<string, object?> arguments)
    {
        // A call without one of the scope arguments is not limited by it, so only an identical call is covered.
        var names = tool.Scope is { } limited && limited.All(n => arguments.GetValueOrDefault(n) is not null) ? limited : arguments.Keys;
        var scope = new JsonObject();
        foreach (var name in names.Distinct().Order(StringComparer.Ordinal))
            scope[name] = Sorted(JsonSerializer.SerializeToNode(arguments.GetValueOrDefault(name)));
        return scope.ToJsonString(ActionGuard.Json);
    }

    private static JsonNode? Sorted(JsonNode? node) => node switch
    {
        JsonObject o => new JsonObject(o.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key, Sorted(p.Value)))),
        JsonArray a => new JsonArray([.. a.Select(Sorted)]),
        _ => node?.DeepClone(),
    };
}
