using A5Soft.DAL.Core.MicroOrm;
using System;
using System.Collections.Generic;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    internal class ClassicClientMap : ClassicClient
    {
#pragma warning disable IDE0052 // Remove unread private members
        private static readonly IdentityMapParentGuid<ClassicClient> _identityMap =
            new IdentityMapParentGuid<ClassicClient>("clients", "id", nameof(Id), () => new ClassicClientMap(),
                c => c.Id, (c, v) => c.Id = v);

        private static readonly FieldMapString<ClassicClient> _nameMap =
            new FieldMapString<ClassicClient>("name", nameof(Name), (c, v) => c.Name = v,
                c => c.Name, FieldPersistenceType.CRUD);

        private static readonly FieldMapDecimal<ClassicClient> _balanceMap =
            new FieldMapDecimal<ClassicClient>("balance", nameof(Balance), (c, v) => c.Balance = v,
                c => c.Balance, FieldPersistenceType.CRUD);

        private static readonly FieldMapInsertedAt<ClassicClient> _insertedAtMap =
            new FieldMapInsertedAt<ClassicClient>("inserted_at", nameof(InsertedAt),
                (c, v) => c.InsertedAt = v, c => c.InsertedAt);

        private static readonly FieldMapInsertedBy<ClassicClient> _insertedByMap =
            new FieldMapInsertedBy<ClassicClient>("inserted_by", nameof(InsertedBy),
                (c, v) => c.InsertedBy = v, c => c.InsertedBy);

        private static readonly FieldMapUpdatedAt<ClassicClient> _updatedAtMap =
            new FieldMapUpdatedAt<ClassicClient>("updated_at", nameof(UpdatedAt),
                (c, v) => c.UpdatedAt = v, c => c.UpdatedAt);

        private static readonly FieldMapUpdatedBy<ClassicClient> _updatedByMap =
            new FieldMapUpdatedBy<ClassicClient>("updated_by", nameof(UpdatedBy),
                (c, v) => c.UpdatedBy = v, c => c.UpdatedBy);

        private static readonly DeletedChildListMap<ClassicClient, ClassicAddress> _deletedAddressesMap =
            new DeletedChildListMap<ClassicClient, ClassicAddress>(nameof(DeletedAddresses), c => c.DeletedAddresses);

        private static readonly ChildListMap<ClassicClient, ClassicAddress> _addressesMap =
            new ChildListMap<ClassicClient, ClassicAddress>(nameof(Addresses), c => c.Addresses,
                (c, v) => c.Addresses = v, a => !a.Id.HasValue, a => true);
#pragma warning restore IDE0052
    }
}
