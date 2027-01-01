using A5Soft.DAL.Core.MicroOrm;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Provides an abstraction over micro ORM functionality for DI.
    /// </summary>
    /// <remarks>Never save the same instance of a business object again after a failed save (insert, update or delete).
    /// The save changes the instance at once, i.e. it sets the new primary keys and clears the list of the deleted children,
    /// and a rollback does not undo that. The next save would silently lose new and deleted children. To retry, e.g. after
    /// a deadlock, make a copy (incl. the children) before the first attempt and pass the copy to the next one. Otherwise
    /// load the object again.</remarks>
    public interface IOrmService
    {
        /// <summary>
        /// Gets an SqlAgent used by the service, e.g. to initiate a transaction.
        /// </summary>
        ISqlAgent Agent { get; }


        /// <summary>
        /// Checks all the custom maps: their properties, the tables and the fields in the database and the tokens of their
        /// queries. Otherwise a mistake is only found when an object of the type is loaded or saved for the first time.
        /// Call it in a test or when the app starts, after the upgrade of the database.
        /// </summary>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <exception cref="AggregateException">all the mistakes that were found</exception>
        Task CheckMapsAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Fetches a business object of type T by its primary key using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business object to fetch</typeparam>
        /// <param name="id">primary key value, e.g. a Guid, not its text</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>null if there is no such business object</returns>
        /// <remarks>The lists of <see cref="ChildListQueryMap{TParent, TChild, TKey}"/> are not loaded, i.e. keep their
        /// initial value.</remarks>
        Task<T> FetchEntityAsync<T>(object id, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches a list of child business objects of type T by parent entity id using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a (child) business objects to fetch</typeparam>
        /// <param name="parentId">parent key value, e.g. a Guid, not its text (it would find nothing); null for those that
        /// do not have a parent</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<List<T>> FetchChildEntitiesAsync<T>(object parentId, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches a list of query results of type T using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a query result to fetch</typeparam>
        /// <param name="parameters">query parameters (if any)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <remarks>Children that are mapped by <see cref="ChildListMap{TParent, TChild}"/> or
        /// <see cref="ChildMap{TParent, TChild}"/> are not loaded, i.e. keep their initial value. Use
        /// <see cref="ChildListQueryMap{TParent, TChild, TKey}"/> or <see cref="FetchEntityAsync{T}"/>.</remarks>
        Task<List<T>> QueryAsync<T>(SqlParam[] parameters, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches a list of query results of type T for custom query using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a query result to fetch</typeparam>
        /// <param name="queryToken">custom query token</param>
        /// <param name="parameters">query parameters (if any)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <remarks>Children that are mapped by <see cref="ChildListMap{TParent, TChild}"/> or
        /// <see cref="ChildMap{TParent, TChild}"/> are not loaded, i.e. keep their initial value. Use
        /// <see cref="ChildListQueryMap{TParent, TChild, TKey}"/> or <see cref="FetchEntityAsync{T}"/>.</remarks>
        Task<List<T>> CustomQueryAsync<T>(string queryToken, SqlParam[] parameters,
            CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches the children of several parents by one query.
        /// </summary>
        /// <typeparam name="T">a type of the children to fetch</typeparam>
        /// <typeparam name="TKey">a type of the parent key, e.g. Guid</typeparam>
        /// <param name="queryToken">custom query token</param>
        /// <param name="parentKeyName">a name of the query result column that contains the parent key;
        /// the column does not have to be mapped by the child</param>
        /// <param name="parameters">query parameters (if any)</param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <returns>lists of the children by the parent key</returns>
        Task<Dictionary<TKey, List<T>>> QueryChildrenAsync<T, TKey>(string queryToken, string parentKeyName,
            SqlParam[] parameters, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches a list of all of the business objects of type T using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business objects to fetch</typeparam>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<List<T>> FetchAllEntitiesAsync<T>(CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for a business object of type T by its primary key using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business object to fetch the data for</typeparam>
        /// <param name="id">primary key value</param> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<LightDataTable> FetchTableAsync<T>(object id, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for query results of type T using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a query result to fetch</typeparam>
        /// <param name="parameters">query parameters (if any)</param> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<LightDataTable> FetchQueryTableAsync<T>(SqlParam[] parameters, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for a business object of type T by parent entity id using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business object to fetch the data for</typeparam>
        /// <param name="parentId">parent key value</param> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<LightDataTable> FetchTableByParentAsync<T>(object parentId, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for all of the business objects of type T using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of business objects to fetch the data for</typeparam>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<LightDataTable> FetchTableForAllAsync<T>(CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for a business object of type T by its primary key using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business object to fetch the data for</typeparam>
        /// <param name="id">primary key value</param> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<ILightDataReader> GetReaderAsync<T>(object id, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Gets a data reader for a list of query results of type T using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a query result to fetch</typeparam>
        /// <param name="parameters">query parameters (if any)</param> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<ILightDataReader> GetQueryReaderAsync<T>(SqlParam[] parameters, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for a business object of type T by parent entity id using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business object to fetch the data for</typeparam>
        /// <param name="parentId">parent key value</param> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<ILightDataReader> GetReaderByParentAsync<T>(object parentId, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for all of the business objects of type T using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of business objects to fetch the data for</typeparam>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<ILightDataReader> GetReaderForAllAsync<T>(CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Loads business object's fields with data from the database.
        /// </summary>
        /// <typeparam name="T">a type of a business object to load the data for</typeparam>
        /// <param name="instance">an instance of the business object to load the fields for</param>
        /// <param name="id">primary key value</param>  
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task LoadObjectFieldsAsync<T>(T instance, object id, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Loads business object's fields with data from the database.
        /// </summary>
        /// <typeparam name="T">a type of a business object to load the data for</typeparam>
        /// <param name="instance">an instance of the business object to load the fields for</param>
        /// <param name="databaseRow">data that was fetched either by 
        /// <see cref="FetchTableAsync{T}"/>, <see cref="FetchTableByParentAsync{T}"/>
        /// or <see cref="FetchTableForAllAsync{T}"/>.</param>
        Task LoadObjectFieldsAsync<T>(T instance, LightDataRow databaseRow) where T : class;

        /// <summary>
        /// Loads business object's fields with data from the database.
        /// </summary>
        /// <typeparam name="T">a type of a business object to load the data for</typeparam>
        /// <param name="instance">an instance of the business object to load the fields for</param>
        /// <param name="reader">reader for the data that was fetched either by
        /// <see cref="GetReaderAsync{T}"/>, <see cref="GetReaderByParentAsync{T}"/>
        /// or <see cref="GetReaderForAllAsync{T}"/>.</param>
        Task LoadObjectFieldsAsync<T>(T instance, ILightDataReader reader) where T : class;

        /// <summary>
        /// Creates a new business object of type T and initializes it with the database data using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business object to fetch</typeparam>
        /// <param name="parameters">parameters for the initialization query defined by
        /// <see cref="MicroOrm.Core.OrmIdentityMapBase{T}.InitQueryToken"/></param> 
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<T> InitEntityAsync<T>(SqlParam[] parameters, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for initialization of a business object of type T.
        /// </summary>
        /// <typeparam name="T">a type of a business object to fetch the initialization data for</typeparam>
        /// <param name="parameters">parameters for the init query defined by
        /// <see cref="MicroOrm.Core.OrmIdentityMapBase{T}.InitQueryToken"/></param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<LightDataTable> FetchInitTableAsync<T>(SqlParam[] parameters, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Fetches data for initialization of a business object of type T.
        /// </summary>
        /// <typeparam name="T">a type of a business object to fetch the initialization data for</typeparam>
        /// <param name="parameters">parameters for the init query defined by
        /// <see cref="MicroOrm.Core.OrmIdentityMapBase{T}.InitQueryToken"/></param>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task<ILightDataReader> GetInitReaderAsync<T>(SqlParam[] parameters, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Initializes new business object's fields with data from the database.
        /// </summary>
        /// <typeparam name="T">a type of a business object to initialize the data for</typeparam>
        /// <param name="instance">an instance of the business object to initialize the fields for</param>
        /// <param name="parameters">parameters for the init query defined by
        /// <see cref="MicroOrm.Core.OrmIdentityMapBase{T}.InitQueryToken"/></param>  
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        Task InitObjectFieldsAsync<T>(T instance, SqlParam[] parameters, CancellationToken cancellationToken = default) where T : class;

        /// <summary>
        /// Initializes new business object's fields with data from the database.
        /// </summary>
        /// <typeparam name="T">a type of a business object to init the data for</typeparam>
        /// <param name="instance">an instance of the business object to init the fields for</param>
        /// <param name="databaseRow">data that was fetched by 
        /// <see cref="FetchInitTableAsync{T}(SqlParam[], CancellationToken)"/>.</param>
        Task InitObjectFieldsAsync<T>(T instance, LightDataRow databaseRow) where T : class;

        /// <summary>
        /// Initializes new business object's fields with data from the database.
        /// </summary>
        /// <typeparam name="T">a type of a business object to init the data for</typeparam>
        /// <param name="instance">an instance of the business object to init the fields for</param>
        /// <param name="reader">reader for the data that was fetched by
        /// <see cref="GetInitReaderAsync{T}(SqlParam[], CancellationToken)"/>.</param>
        Task InitObjectFieldsAsync<T>(T instance, ILightDataReader reader) where T : class;

        /// <summary>
        /// Inserts properties of a business object of type T into the database using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business object to insert</typeparam>
        /// <param name="instance">an instance of business object to insert</param>
        /// <param name="userId">a user identifier (e.g. email) for audit field InsertedBy 
        /// (only applicable if the entity implements standard audit fields)</param>
        /// <param name="extraParameters">extra parameters for insert if some of the business object data
        /// fields are not reflected as properties, e.g. operation type, parent id etc.;
        /// this kind of fields shall be insert only; name of a parameter for such a field shall
        /// match database field name</param>
        /// <remarks>Never save the same instance again after a failed save, see the remarks of <see cref="IOrmService"/>.</remarks>
        Task ExecuteInsertAsync<T>(T instance, string userId = null, SqlParam[] extraParameters = null) where T : class;

        /// <summary>
        /// Inserts properties of a child business object of type T into the database using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a child business object to insert</typeparam>
        /// <param name="instance">an instance of business object to insert</param>
        /// <param name="userId">a user identifier (e.g. email) for audit field InsertedBy 
        /// (only applicable if the entity implements standard audit fields)</param>
        /// <param name="parentId">parent ID value of the new child object</param>
        Task ExecuteInsertChildAsync<T>(T instance, object parentId, string userId = null) where T : class;

        /// <summary>
        /// Updates properties of a business object of type T in the database using integrated micro ORM.
        /// </summary>
        /// <typeparam name="T">a type of a business object to update</typeparam>
        /// <param name="instance">an instance of business object to update</param>
        /// <param name="userId">a user identifier (e.g. email) for audit field UpdatedBy 
        /// (only applicable if the entity implements standard audit fields)</param>
        /// <param name="scope">a scope of the update operation; a business objects can define
        /// different update scopes (different collections of properties) as an ENUM
        /// which nicely converts into int.</param>
        /// <returns>a number of rows updated, without the children; zero means that the object is not saved, i.e. it does not
        /// exist in the database any more, or nothing belongs to the scope</returns>
        /// <exception cref="ArgumentException">Several scopes are combined, but the map does not say that they are flags,
        /// see <see cref="MicroOrm.Core.OrmIdentityMapBase{T}.ScopeIsFlag"/>.</exception>
        /// <remarks>A changed child that does not exist in the database any more is silently not saved.
        /// Never save the same instance again after a failed save, see the remarks of <see cref="IOrmService"/>.</remarks>
        Task<int> ExecuteUpdateAsync<T>(T instance, string userId = null, int? scope = null) where T : class;

        /// <summary>
        /// Updates some of the fields of one business object without loading it.
        /// </summary>
        /// <typeparam name="T">a type of the business object; its map defines the table and the primary key</typeparam>
        /// <param name="primaryKey">a primary key value of the business object</param>
        /// <param name="fields">new values; a name of a parameter is a name of the database field</param>
        /// <returns>a number of rows affected</returns>
        /// <remarks>Audit fields (if any) are only updated if they are a part of <paramref name="fields"/>.</remarks>
        Task<int> UpdateFieldsAsync<T>(object primaryKey, params SqlParam[] fields) where T : class;

        /// <summary>
        /// Updates some of the fields of one business object without loading it.
        /// </summary>
        /// <typeparam name="T">a type of the business object; its map defines the table, the primary key and the fields</typeparam>
        /// <param name="primaryKey">a primary key value of the business object</param>
        /// <param name="setFields">sets the new values, e.g.
        /// entity => entity.Set(x => x.Comments, text).Set(x => x.State, newState)</param>
        /// <returns>a number of rows affected</returns>
        /// <remarks>The values are converted by the field maps in the same way as when the whole business object is saved.
        /// Audit fields (if any) are only updated if they are set by <paramref name="setFields"/>.</remarks>
        Task<int> UpdateFieldsAsync<T>(object primaryKey, Action<FieldValues<T>> setFields) where T : class;

        /// <summary>
        /// Deletes a business object of type T from the database.
        /// </summary>
        /// <typeparam name="T">a type of a business object to delete</typeparam>
        /// <param name="instance">an instance of the business object to delete</param>
        /// <param name="skipIfNoPrimaryKey">whether to do nothing if the object does not have a primary key,
        /// i.e. is not saved yet; otherwise it is an exception</param>
        /// <returns>a number of rows deleted</returns>
        /// <remarks>The children are not deleted, unless the database does it (ON DELETE CASCADE).</remarks>
        Task<int> ExecuteDeleteAsync<T>(T instance, bool skipIfNoPrimaryKey = false) where T : class;

        /// <summary>
        /// Deletes a business object of type T from the database.
        /// </summary>
        /// <typeparam name="T">a type of a business object to delete</typeparam>
        /// <param name="primaryKey">a primary key value of the business object to delete</param>
        /// <returns>a number of rows deleted</returns>
        /// <remarks>The children are not deleted, unless the database does it (ON DELETE CASCADE).</remarks>
        Task<int> ExecuteDeleteAsync<T>(object primaryKey) where T : class;
    }
}
