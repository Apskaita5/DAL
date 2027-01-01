using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent.Internal;
using System;
using System.Linq.Expressions;

namespace A5Soft.DAL.Core.MicroOrm.Fluent
{
    /// <summary>
    /// Describes a <see cref="ChildMap{TParent, TChild}"/>, see <see cref="EntityMapBuilder{T}.Child{TChild}"/>.
    /// </summary>
    /// <typeparam name="T">a type of the business object that is described</typeparam>
    /// <typeparam name="TChild">a type of the child</typeparam>
    public sealed class ChildMapBuilder<T, TChild> : EntityMapBuilder<T> where T : class where TChild : class
    {
        private readonly Expression<Func<T, TChild>> _property;
        private Func<TChild, bool> _isNew;
        private FieldPersistenceType? _persistenceType;
        private int? _updateScope;
        private bool _required;


        internal ChildMapBuilder(EntityMapSettings<T> settings, Expression<Func<T, TChild>> property) : base(settings)
        {
            _property = property ?? throw new ArgumentNullException(nameof(property));
        }


        /// <summary>
        /// Saves the child with its parent. If the property is set to null or to another child, delete the old one yourself,
        /// see the remarks of <see cref="ChildMap{TParent, TChild}"/>.
        /// </summary>
        /// <param name="isNew">a method to get a value indicating whether the child is new</param>
        public ChildMapBuilder<T, TChild> SavedWithParent(Func<TChild, bool> isNew)
        {
            _isNew = isNew;
            return this;
        }

        /// <summary>
        /// Sets when the value is loaded and saved. CRUD by default.
        /// </summary>
        /// <param name="persistenceType">type of the field persistence</param>
        public ChildMapBuilder<T, TChild> WithPersistence(FieldPersistenceType persistenceType)
        {
            _persistenceType = persistenceType;
            return this;
        }

        /// <summary>
        /// Only updates the value if this scope is updated.
        /// </summary>
        /// <param name="updateScope">an update scope, i.e. an enum of the application</param>
        public ChildMapBuilder<T, TChild> InUpdateScope(int updateScope)
        {
            _updateScope = updateScope;
            return this;
        }

        /// <summary>
        /// The child cannot be null.
        /// </summary>
        public ChildMapBuilder<T, TChild> Required()
        {
            _required = true;
            return this;
        }


        internal void CreateMap(EntityMaps<T> maps)
        {
            var propInfo = _property.GetPropInfo();
            if (null == _isNew) throw new InvalidOperationException(
                $"{typeof(T).Name}.{propInfo.Name} needs SavedWithParent.");

            maps.Children.Add(new ChildMap<T, TChild>(propInfo.Name, !_required, _property.Compile(),
                ColumnLoader.CompileSetter<T, TChild>(propInfo), _isNew, _persistenceType ?? FieldPersistenceType.CRUD,
                _updateScope));
            maps.OtherProperties.Add(propInfo.Name);
        }
    }
}
