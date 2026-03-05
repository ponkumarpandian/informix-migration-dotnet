using InformixMigration.Core.Interfaces.Repositories;
using InformixMigration.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InformixMigration.Infrastructure.Repositories;

/// <summary>
/// CategoryRepository — category hierarchy traversal implemented with an
/// iterative BFS loop using EF Core LINQ, replacing the iterative temp-table
/// approach in sp_get_category_tree.
/// </summary>
public class CategoryRepository : ICategoryRepository
{
    private readonly InformixDbContext _ctx;
    public CategoryRepository(InformixDbContext ctx) => _ctx = ctx;

    // ── SP 15 equivalent: sp_get_category_tree (BFS using LINQ) ──────────────
    public async Task<IEnumerable<(int Id, int ParentId, string Name, int Depth)>> GetTreeAsync(int rootId)
    {
        // Load ALL categories once to avoid N+1 queries during BFS
        var allCategories = await _ctx.Categories
            .AsNoTracking()
            .Select(c => new { c.CategoryId, c.ParentId, c.CategoryName })
            .ToListAsync();

        var lookup = allCategories
            .ToLookup(c => c.ParentId ?? 0, c => c);

        var result  = new List<(int Id, int ParentId, string Name, int Depth)>();
        var queue   = new Queue<(int nodeId, int depth)>();
        queue.Enqueue((rootId, 0));

        while (queue.Count > 0)
        {
            var (nodeId, depth) = queue.Dequeue();

            var node = allCategories.FirstOrDefault(c => c.CategoryId == nodeId);
            if (node is null) continue;

            result.Add((node.CategoryId, node.ParentId ?? 0, node.CategoryName, depth));

            // Enqueue children (from pre-loaded lookup)
            foreach (var child in lookup[nodeId])
                queue.Enqueue((child.CategoryId, depth + 1));
        }

        return result.OrderBy(r => r.Depth).ThenBy(r => r.Id);
    }
}
