using A5Soft.DAL.Core.DbSchema.Fluent;

namespace A5Soft.DAL.Core.Test
{
    internal sealed class TestUpgrade1 : DbUpgrade
    {
        public override int Version => 1;

        public override void Upgrade(UpgradeBuilder db)
            => db.CreateTable("a", t => t.Field("id").Integer().PrimaryKey());
    }
}
