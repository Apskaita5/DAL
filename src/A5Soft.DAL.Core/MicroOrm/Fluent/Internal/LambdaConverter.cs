using System;

namespace A5Soft.DAL.Core.MicroOrm.Fluent.Internal
{
    /// <summary>
    /// A converter that consists of two methods, see <see cref="FieldMapBuilder{T, TProperty}"/>.
    /// </summary>
    internal sealed class LambdaConverter<TProperty, TDatabase> : IDbValueConverter<TProperty, TDatabase>
    {
        private readonly Func<TProperty, TDatabase> _save;
        private readonly Func<TDatabase, TProperty> _load;


        public LambdaConverter(Func<TProperty, TDatabase> save, Func<TDatabase, TProperty> load)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _load = load ?? throw new ArgumentNullException(nameof(load));
        }


        TDatabase IDbValueConverter<TProperty, TDatabase>.Convert(TProperty value) => _save(value);

        TProperty IDbValueConverter<TProperty, TDatabase>.Convert(TDatabase value) => _load(value);
    }
}
