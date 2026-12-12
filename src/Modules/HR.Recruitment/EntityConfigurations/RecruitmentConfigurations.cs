using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Recruitment.Entities;

public class JobPostingConfiguration : IEntityTypeConfiguration<JobPosting>
{
    public void Configure(EntityTypeBuilder<JobPosting> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.ReferenceNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.ReferenceNumber }).IsUnique();
        builder.Property(p => p.Title).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Department).HasMaxLength(100);
        builder.Property(p => p.Location).HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(5000);
        builder.Property(p => p.Requirements).HasMaxLength(5000);
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(JobPostingStatus.Draft);
        builder.Property(p => p.SalaryRangeMin).HasColumnType("decimal(19,4)");
        builder.Property(p => p.SalaryRangeMax).HasColumnType("decimal(19,4)");
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Applications).WithOne(a => a.JobPosting).HasForeignKey(a => a.JobPostingId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.ApplicantFirstName).IsRequired().HasMaxLength(100);
        builder.Property(a => a.ApplicantLastName).IsRequired().HasMaxLength(100);
        builder.Property(a => a.Email).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Phone).HasMaxLength(30);
        builder.Property(a => a.ResumePath).HasMaxLength(500);
        builder.Property(a => a.CoverLetter).HasMaxLength(5000);
        builder.Property(a => a.Status).HasConversion<int>().HasDefaultValue(ApplicationStatus.Received);
        builder.Property(a => a.Source).HasMaxLength(100);
        builder.Property(a => a.Notes).HasMaxLength(2000);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.JobPosting).WithMany(p => p.Applications).HasForeignKey(a => a.JobPostingId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(a => a.Interviews).WithOne(i => i.JobApplication).HasForeignKey(i => i.JobApplicationId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class InterviewConfiguration : IEntityTypeConfiguration<Interview>
{
    public void Configure(EntityTypeBuilder<Interview> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.InterviewerName).HasMaxLength(200);
        builder.Property(i => i.InterviewType).HasConversion<int>();
        builder.Property(i => i.Result).HasConversion<int>();
        builder.Property(i => i.Feedback).HasMaxLength(2000);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.JobApplication).WithMany(a => a.Interviews).HasForeignKey(i => i.JobApplicationId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class OfferLetterConfiguration : IEntityTypeConfiguration<OfferLetter>
{
    public void Configure(EntityTypeBuilder<OfferLetter> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(o => o.CompanyId).IsRequired();
        builder.HasIndex(o => o.CompanyId);
        builder.Property(o => o.OfferedSalary).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(o => o.Status).HasConversion<int>().HasDefaultValue(OfferStatus.Sent);
        builder.Property(o => o.Terms).HasMaxLength(5000);
        builder.HasOne(o => o.Company).WithMany().HasForeignKey(o => o.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.JobApplication).WithMany().HasForeignKey(o => o.JobApplicationId).OnDelete(DeleteBehavior.Cascade);
    }
}
