using System;
using System.Collections.Generic;
using System.Linq;

namespace Mwm.LevelProgression
{
    public sealed class KeyedLevelCatalog
    {
        public string Version { get; }
        public IReadOnlyList<string> ActiveIds { get; }
        internal Func<IReadOnlyDictionary<string, LevelProgress>, IReadOnlyList<string>, IEnumerable<string>> Unlock { get; }

        public KeyedLevelCatalog(string version, IEnumerable<string> activeIds,
            Func<IReadOnlyDictionary<string, LevelProgress>, IReadOnlyList<string>, IEnumerable<string>> unlock)
        {
            if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("Supply a catalog version.", nameof(version));
            var ids = (activeIds ?? throw new ArgumentNullException(nameof(activeIds))).ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
                throw new ArgumentException("Active level IDs must be nonempty and unique.", nameof(activeIds));
            Version = version;
            ActiveIds = Array.AsReadOnly(ids);
            Unlock = unlock ?? throw new ArgumentNullException(nameof(unlock));
        }
    }
}
