using A5Soft.DAL.Core.MicroOrm;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    internal class ClassicAddressMap : ClassicAddress
    {
#pragma warning disable IDE0052 // Remove unread private members
        private static readonly IdentityMapChildGuid<ClassicAddress> _identityMap =
            new IdentityMapChildGuid<ClassicAddress>("addresses", "id", nameof(Id), "client_id",
                () => new ClassicAddressMap(), c => c.Id, (c, v) => c.Id = v);

        private static readonly FieldMapString<ClassicAddress> _cityMap =
            new FieldMapString<ClassicAddress>("city", nameof(City), (c, v) => c.City = v,
                c => c.City, FieldPersistenceType.CRUD);
#pragma warning restore IDE0052
    }
}
