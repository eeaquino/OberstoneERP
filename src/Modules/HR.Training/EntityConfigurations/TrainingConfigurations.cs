using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Training.Entities;

public class TrainingCourseConfiguration : IEntityTypeConfiguration<TrainingCourse>
{
    public void Configure(EntityTypeBuilder<TrainingCourse> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.Code }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(2000);
        builder.Property(c => c.Category).HasConversion<int>().HasDefaultValue(TrainingCategory.Technical);
        builder.Property(c => c.CostPerAttendee).HasColumnType("decimal(19,4)");
        builder.Property(c => c.Provider).HasMaxLength(200);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Sessions).WithOne(s => s.TrainingCourse).HasForeignKey(s => s.TrainingCourseId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TrainingSessionConfiguration : IEntityTypeConfiguration<TrainingSession>
{
    public void Configure(EntityTypeBuilder<TrainingSession> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.Location).HasMaxLength(200);
        builder.Property(s => s.Instructor).HasMaxLength(200);
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(TrainingSessionStatus.Scheduled);
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.TrainingCourse).WithMany(c => c.Sessions).HasForeignKey(s => s.TrainingCourseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(s => s.Enrollments).WithOne(e => e.TrainingSession).HasForeignKey(e => e.TrainingSessionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TrainingEnrollmentConfiguration : IEntityTypeConfiguration<TrainingEnrollment>
{
    public void Configure(EntityTypeBuilder<TrainingEnrollment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.HasIndex(e => new { e.TrainingSessionId, e.EmployeeId }).IsUnique();
        builder.Property(e => e.CompletionStatus).HasConversion<int>().HasDefaultValue(EnrollmentCompletionStatus.Enrolled);
        builder.Property(e => e.Score).HasColumnType("decimal(5,2)");
        builder.Property(e => e.Comments).HasMaxLength(1000);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.TrainingSession).WithMany(s => s.Enrollments).HasForeignKey(e => e.TrainingSessionId).OnDelete(DeleteBehavior.Cascade);
    }
}
