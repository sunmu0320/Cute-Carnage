using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Finds a walk around the base's obstacles to a build spot. The map is made from the live colliders on each
/// request (about 20 ms), so new fences and towers count without anything to keep up to date.</summary>
public static class BaseWalkPath
{
    private const float AgentRadius = 0.48f, AgentHeight = 1.8f, AgentClimb = 0.25f;

    /// <summary>Shortest path to any of the <paramref name="stands"/>; null when none can be reached.</summary>
    public static Vector3[] Find(Transform player, Vector3[] stands, Vector3 center, float radius)
    {
        var bounds = new Bounds(center, new Vector3(2f * radius + 8f, 12f, 2f * radius + 8f));
        bounds.Encapsulate(player.position);
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
        sources.RemoveAll(s => s.component != null && s.component.transform.IsChildOf(player));

        NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = AgentRadius;
        settings.agentHeight = AgentHeight;
        settings.agentClimb = AgentClimb;
        NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        NavMeshDataInstance map = NavMesh.AddNavMeshData(data);
        try
        {
            if (!NavMesh.SamplePosition(player.position, out NavMeshHit start, 2f, NavMesh.AllAreas)) return null;
            Vector3[] best = null;
            float bestLength = float.MaxValue;
            var path = new NavMeshPath();
            foreach (Vector3 stand in stands)
            {
                if (!NavMesh.SamplePosition(stand, out NavMeshHit end, 0.4f, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) continue;
                Vector3[] corners = path.corners;
                float length = 0f;
                for (int c = 1; c < corners.Length; c++) length += Vector3.Distance(corners[c - 1], corners[c]);
                if (length >= bestLength) continue;
                bestLength = length;
                best = corners;
            }
            return best;
        }
        finally
        {
            map.Remove();
            Object.DestroyImmediate(data); // removing the instance does not free the data
        }
    }
}
