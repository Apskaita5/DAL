using A5Soft.DAL.Core.DbSchema.Fluent;

namespace A5Soft.DAL.Core.Test
{
    internal sealed class TestUpgrade2 : DbUpgrade
    {
        public override int Version => 2;

        public override void Upgrade(UpgradeBuilder db)
            => db.DropTable("a");
    }
}
