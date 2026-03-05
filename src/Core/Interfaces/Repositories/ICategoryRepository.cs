using InformixMigration.Core.Models;

namespace InformixMigration.Core.Interfaces.Repositories;

public interface ICategoryRepository
{
    Task<IEnumerable<(int Id, int ParentId, string Name, int Depth)>> GetTreeAsync(int rootId);
}
