using System.Collections.Immutable;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal class AreaService(IReeRandomizerContext context) {
    private readonly Dictionary<Guid, Area> _guidToArea = [];
    private ImmutableArray<Area> _areas = [];
    private ImmutableArray<Area> _enemyAreas = [];
    private bool _isLoaded;
    private bool _areEnemyAreasLoaded;

    public ImmutableArray<Area> Areas {
        get {
            EnsureLoaded();
            return _areas;
        }
        private set => _areas = value;
    }

    public IReeRandomizerContext Context { get; } = context;

    public void LoadAreas() => EnsureLoaded();

    public ImmutableArray<Area> EnemyAreas {
        get {
            EnsureEnemyAreasLoaded();
            return _enemyAreas;
        }
    }

    private void EnsureLoaded() {
        if (_isLoaded)
            return;

        LoadAreasCore();
        _isLoaded = true;
    }

    private void LoadAreasCore() {
        Areas = AreaDefinitionRepository.Default.All
            .Where(a => a.Dlc == null)
            .AsParallel()
            .Select(d => new Area(Context, d))
            .OrderBy(x => x.Path, StringComparer.Ordinal)
            .ToImmutableArray();

        _guidToArea.Clear();

        foreach (var area in _areas) {
            area.MapGameObjectGuids(_guidToArea);
        }
    }

    private void EnsureEnemyAreasLoaded() {
        if (_areEnemyAreasLoaded)
            return;

        LoadEnemyAreasCore();
        _areEnemyAreasLoaded = true;
    }

    private void LoadEnemyAreasCore() {
        var targetRepository = AreaSceneTargetRepository.Default;
        if (targetRepository.All.Count == 0) {
            EnsureLoaded();
            _enemyAreas = Areas
                .Where(area => area.EnemyGenerators.Length != 0)
                .ToImmutableArray();
            return;
        }

        var definitionsByPath = AreaDefinitionRepository.Default.All
            .Where(area => area.Dlc == null)
            .ToDictionary(area => area.Path, StringComparer.OrdinalIgnoreCase);
        _enemyAreas = targetRepository.All
            .Where(targets => targets.GetEnemyGeneratorGuids().Count != 0)
            .Select(targets => definitionsByPath.GetValueOrDefault(targets.Path))
            .Where(definition => definition != null)
            .AsParallel()
            .Select(definition => new Area(Context, definition!, AreaScanMode.IndexedTargets))
            .Where(area => area.EnemyGenerators.Length != 0)
            .OrderBy(area => area.Path, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    public Area? FindAreaContainingGameObject(Guid guid) {
        EnsureLoaded();
        _guidToArea.TryGetValue(guid, out var area);
        return area;
    }
}
