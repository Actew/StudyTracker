using Microsoft.EntityFrameworkCore;
using Npgsql;
namespace StudyTracker.API.Services;

internal static class CategoryConstraint
{
    internal static bool IsReferenceViolation(DbUpdateException ex) => ex.InnerException is PostgresException
    {
        SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation,
        ConstraintName: "FK_Studies_Categories_CategoryId"
    };
}
