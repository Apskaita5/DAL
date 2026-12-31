using A5Soft.DAL.Core.DbSchema.Fluent;
using System;

namespace A5Soft.DAL.SQLite.Test.Infrastructure
{
    /// <summary>
    /// A version of the database that is described by the test itself.
    /// </summary>
    public sealed class TestUpgrade : DbUpgrade
    {
        private readonly int _version;
        private readonly Action<UpgradeBuilder> _upgrade;
        private readonly Action<UpgradeBuilder> _downgrade;


        public TestUpgrade(int version, Action<UpgradeBuilder> upgrade, Action<UpgradeBuilder> downgrade = null)
        {
            _version = version;
            _upgrade = upgrade;
            _downgrade = downgrade;
        }


        public override int Version => _version;

        public override void Upgrade(UpgradeBuilder db) => _upgrade(db);

        public override void Downgrade(UpgradeBuilder db)
        {
            if (null == _downgrade) base.Downgrade(db);
            else _downgrade(db);
        }
    }
}
