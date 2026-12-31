namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Kinds of the database errors that do not depend on the engine, see <see cref="SqlException.Kind"/>.
    /// </summary>
    public enum SqlErrorKind
    {
        /// <summary>
        /// Any other error, e.g. a syntax error, a missing table or a value that is too long.
        /// </summary>
        Other,

        /// <summary>
        /// A row with the same primary key or the same value of a unique index already exists.
        /// </summary>
        DuplicateKey,

        /// <summary>
        /// The referenced row does not exist, or the row cannot be deleted, because other rows reference it.
        /// </summary>
        ForeignKey,

        /// <summary>
        /// Two transactions waited for each other. The database has rolled back this one.
        /// </summary>
        Deadlock,

        /// <summary>
        /// Another transaction held a lock for too long. SQLite: also "database is locked".
        /// </summary>
        Locked,

        /// <summary>
        /// The statement took longer than <see cref="ISqlAgent.QueryTimeOut"/>.
        /// </summary>
        Timeout,

        /// <summary>
        /// The user name or the password is wrong, or the user does not have the rights to use the database.
        /// Always a <see cref="SqlAuthenticationException"/>.
        /// </summary>
        AccessDenied,

        /// <summary>
        /// A connection could not be opened, e.g. the server is down or unreachable, it has too many connections or
        /// all the connections of the pool are in use. SQLite: the file cannot be opened.
        /// </summary>
        ConnectionFailed,

        /// <summary>
        /// The connection was lost while it was used.
        /// </summary>
        ConnectionLost
    }
}
