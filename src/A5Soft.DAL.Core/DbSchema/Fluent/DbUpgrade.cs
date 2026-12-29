using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace A5Soft.DAL.Core.DbSchema.Fluent
{
    /// <summary>
    /// Describes the changes of one version of the database. The class needs a constructor without parameters
    /// and is found by <see cref="FindAll"/>.
    /// </summary>
    /// <remarks>Never change an upgrade that has already been delivered, write a new one. The same applies to the SQL
    /// statements that it uses.</remarks>
    public abstract class DbUpgrade
    {
        /// <summary>
        /// Gets the version of the database after the upgrade. The versions of an app are 1, 2, 3 etc.
        /// </summary>
        public abstract int Version { get; }

        /// <summary>
        /// Describes the changes from the previous version to this one.
        /// </summary>
        /// <param name="db">a builder that collects the changes in their order</param>
        public abstract void Upgrade(UpgradeBuilder db);

        /// <summary>
        /// Describes the changes from this version back to the previous one. If it is not overridden, the version
        /// cannot be downgraded.
        /// </summary>
        /// <param name="db">a builder that collects the changes in their order</param>
        public virtual void Downgrade(UpgradeBuilder db) => throw new NotSupportedException(
            $"{GetType().Name} (version {Version}) cannot be downgraded.");


        /// <summary>
        /// Creates all the upgrades of an assembly.
        /// </summary>
        /// <param name="assembly">an assembly of the app or of a plugin</param>
        public static List<DbUpgrade> FindAll(Assembly assembly)
        {
            if (null == assembly) throw new ArgumentNullException(nameof(assembly));

            return assembly.GetTypes()
                .Where(t => typeof(DbUpgrade).IsAssignableFrom(t) && !t.IsAbstract)
                .Select(t => (DbUpgrade)Activator.CreateInstance(t, true))
                .OrderBy(u => u.Version)
                .ToList();
        }
    }
}
