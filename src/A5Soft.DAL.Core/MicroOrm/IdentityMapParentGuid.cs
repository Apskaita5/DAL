using A5Soft.DAL.Core.MicroOrm.Core;
using System;

namespace A5Soft.DAL.Core.MicroOrm
{
    public sealed class IdentityMapParentGuid<T> : OrmIdentityMapBase<T> where T : class
    {
        public IdentityMapParentGuid(string tableName, string primaryKeyFieldName,
            string primaryKeyPropName, Func<T> factoryMethod, Func<T, Guid?> primaryKeyGetter,
            Action<T, Guid?> primaryKeySetter, string fetchQueryToken = null, string fetchAllQueryToken = null,
            string initQueryToken = null, bool scopeIsFlag = false)
            : base(tableName, null, primaryKeyFieldName, primaryKeyPropName, false, fetchQueryToken,
                  null, fetchAllQueryToken, initQueryToken, null, scopeIsFlag, factoryMethod)
        {
            PrimaryKeyGetter = primaryKeyGetter ?? throw new ArgumentNullException(nameof(primaryKeyGetter));
            PrimaryKeySetter = primaryKeySetter ?? throw new ArgumentNullException(nameof(primaryKeySetter));
            PrimaryKeyUpdatable = false;
        }


        /// <summary>
        /// Gets a primary key value.
        /// </summary>
        public Func<T, Guid?> PrimaryKeyGetter { get; }

        /// <summary>
        /// Sets a primary key value.
        /// </summary>
        public Action<T, Guid?> PrimaryKeySetter { get; }

        public override bool PrimaryKeyUpdatable { get; }


        internal override void InitPrimaryKey(T instance, ISqlAgent agent)
        {
            if (HasPrimaryKey(instance)) return;

            PrimaryKeySetter(instance, agent.TimeOrderedGuidKeys
                ? TimeOrderedGuid.Create(agent.GuidStoredAsBlob)
                : Guid.NewGuid());
        }

        internal override SqlParam GetPrimaryKeyParamForInsert(T instance)
        {
            // the key is only missing here if OrmEntityMap.GetParamsForInsert is called directly
            if (!HasPrimaryKey(instance)) PrimaryKeySetter(instance, Guid.NewGuid());
            var value = PrimaryKeyGetter(instance).Value;
            return SqlParam.Create(PrimaryKeyFieldName, value);
        }

        internal override SqlParam GetPrimaryKeyParamForUpdateSet(T instance)
        {
            throw new NotSupportedException();
        }

        internal override SqlParam GetPrimaryKeyParamForUpdateWhere(T instance, string paramName)
        {
            var value = PrimaryKeyGetter(instance);
            if (!value.HasValue) throw new InvalidOperationException(
                $"Entity {typeof(T).FullName} doesn't have a primary key, i.e. its a new entity.");
            if (value.Value == Guid.Empty) throw new InvalidOperationException(
                $"Guid primary key cannot be empty (all zeros) (entity {typeof(T).FullName}).");

            return SqlParam.Create(PrimaryKeyFieldName, value.Value);
        }

        internal override bool HasPrimaryKey(T instance)
        {
            var value = PrimaryKeyGetter(instance);
            return value.HasValue && value.Value != Guid.Empty;
        }

        internal override void SetPrimaryKeyAutoIncrementValue(T instance, long nid)
        {
            throw new NotSupportedException();
        }

        internal override void LoadPrimaryKeyValue(T instance, LightDataRow row)
        {
            var value = row.GetGuid(PrimaryKeyPropName);
            PrimaryKeySetter(instance, value);
        }

        internal override void LoadPrimaryKeyValue(T instance, ILightDataReader reader)
        {
            var value = reader.GetGuid(PrimaryKeyPropName);
            PrimaryKeySetter(instance, value);
        }

        internal override void UpdatePrimaryKey(T instance)
        {
            // do nothing, guid id is not entered by a user 
        }

        internal override void DeletePrimaryKey(T instance)
        {
            PrimaryKeySetter(instance, null);
        }

        internal override object GetPrimaryKey(T instance)
        {
            return PrimaryKeyGetter(instance);
        }
    }
}
