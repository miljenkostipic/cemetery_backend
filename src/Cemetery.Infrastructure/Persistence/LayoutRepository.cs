using Cemetery.Application.Abstractions;
using Cemetery.Domain.Layout;
using Microsoft.EntityFrameworkCore;
using CemeteryPlace = Cemetery.Domain.Layout.Cemetery;

namespace Cemetery.Infrastructure.Persistence;

internal sealed class LayoutRepository(CemeteryDbContext db) : ILayoutRepository
{
    public Task AddCemeteryAsync(CemeteryPlace cemetery, CancellationToken cancellationToken)
    {
        db.Cemeteries.Add(cemetery);
        return Task.CompletedTask;
    }

    public Task<CemeteryPlace?> FindCemeteryAsync(Guid id, CancellationToken cancellationToken) =>
        db.Cemeteries.FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CemeteryPlace>> ListCemeteriesAsync(CancellationToken cancellationToken) =>
        await db.Cemeteries.OrderBy(entity => entity.Name).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task AddSectionAsync(Section section, CancellationToken cancellationToken)
    {
        db.Sections.Add(section);
        return Task.CompletedTask;
    }

    public Task<Section?> FindSectionAsync(Guid id, CancellationToken cancellationToken) =>
        db.Sections.FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Section>> ListSectionsAsync(Guid cemeteryId, CancellationToken cancellationToken) =>
        await db.Sections.Where(entity => entity.CemeteryId == cemeteryId).OrderBy(entity => entity.Code).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<bool> SectionCodeExistsAsync(Guid cemeteryId, string code, CancellationToken cancellationToken) =>
        db.Sections.AnyAsync(entity => entity.CemeteryId == cemeteryId && entity.Code == code, cancellationToken);

    public async Task RemoveSectionAsync(Section section, CancellationToken cancellationToken)
    {
        var sites = await db.GraveSites.Where(site => site.SectionId == section.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        await RemoveRecordsAsync(sites.Select(site => site.Id).ToArray(), cancellationToken).ConfigureAwait(false);
        var rows = await db.GraveRows.Where(row => row.SectionId == section.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.GraveSites.RemoveRange(sites);
        db.GraveRows.RemoveRange(rows);
        db.Sections.Remove(section);
    }

    private async Task RemoveRecordsAsync(Guid[] siteIds, CancellationToken cancellationToken)
    {
        if (siteIds.Length == 0)
            return;

        await RemoveWorkAsync(siteIds, cancellationToken).ConfigureAwait(false);
        await RemoveBillingAsync(siteIds, cancellationToken).ConfigureAwait(false);
        await RemoveRightsAsync(siteIds, cancellationToken).ConfigureAwait(false);
        await RemoveRegisterAsync(siteIds, cancellationToken).ConfigureAwait(false);
    }

    private async Task RemoveWorkAsync(Guid[] siteIds, CancellationToken cancellationToken)
    {
        var orders = await db.WorkOrders.Where(order => siteIds.Contains(order.GraveSiteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        await RemovePhotosAsync(orders.Select(order => order.Id).ToArray(), cancellationToken).ConfigureAwait(false);
        db.WorkOrders.RemoveRange(orders);
        var permits = await db.MonumentPermits.Where(permit => siteIds.Contains(permit.GraveSiteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.MonumentPermits.RemoveRange(permits);
    }

    private async Task RemovePhotosAsync(Guid[] orderIds, CancellationToken cancellationToken)
    {
        if (orderIds.Length == 0)
            return;

        var photos = await db.WorkOrderPhotos.Where(photo => orderIds.Contains(photo.WorkOrderId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.WorkOrderPhotos.RemoveRange(photos);
    }

    private async Task RemoveBillingAsync(Guid[] siteIds, CancellationToken cancellationToken)
    {
        var charges = await db.Charges.Where(charge => siteIds.Contains(charge.GraveSiteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        await RemovePaymentsAsync(charges.Select(charge => charge.Id).ToArray(), cancellationToken).ConfigureAwait(false);
        db.Charges.RemoveRange(charges);
    }

    private async Task RemovePaymentsAsync(Guid[] chargeIds, CancellationToken cancellationToken)
    {
        if (chargeIds.Length == 0)
            return;

        var payments = await db.Payments.Where(payment => chargeIds.Contains(payment.ChargeId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.Payments.RemoveRange(payments);
    }

    private async Task RemoveRightsAsync(Guid[] siteIds, CancellationToken cancellationToken)
    {
        var rights = await db.GraveRights.Include(right => right.Shares).Where(right => siteIds.Contains(right.GraveSiteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.GraveRights.RemoveRange(rights);
        var documents = await db.SiteDocuments.Where(document => siteIds.Contains(document.GraveSiteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.SiteDocuments.RemoveRange(documents);
        var reservations = await db.Reservations.Where(reservation => siteIds.Contains(reservation.GraveSiteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.Reservations.RemoveRange(reservations);
    }

    private async Task RemoveRegisterAsync(Guid[] siteIds, CancellationToken cancellationToken)
    {
        var requests = await db.OfficeRequests.Where(request => request.GraveSiteId != null && siteIds.Contains(request.GraveSiteId.Value)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.OfficeRequests.RemoveRange(requests);
        var funerals = await db.Funerals.Where(funeral => siteIds.Contains(funeral.GraveSiteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.Funerals.RemoveRange(funerals);
        var interments = await db.Interments.Where(interment => siteIds.Contains(interment.GraveSiteId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        db.Interments.RemoveRange(interments);
    }

    public Task AddRowAsync(GraveRow row, CancellationToken cancellationToken)
    {
        db.GraveRows.Add(row);
        return Task.CompletedTask;
    }

    public Task<int> CountRowsAsync(Guid sectionId, CancellationToken cancellationToken) =>
        db.GraveRows.CountAsync(entity => entity.SectionId == sectionId, cancellationToken);

    public async Task<IReadOnlyList<GraveRow>> ListRowsAsync(Guid sectionId, CancellationToken cancellationToken) =>
        await db.GraveRows.Where(entity => entity.SectionId == sectionId).OrderBy(entity => entity.Label).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task AddGraveSiteAsync(GraveSite site, CancellationToken cancellationToken)
    {
        db.GraveSites.Add(site);
        return Task.CompletedTask;
    }

    public Task<GraveSite?> FindGraveSiteAsync(Guid id, CancellationToken cancellationToken) =>
        db.GraveSites.FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

    public Task RemoveGraveSitesAsync(IReadOnlyList<GraveSite> sites, CancellationToken cancellationToken)
    {
        db.GraveSites.RemoveRange(sites);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<GraveSite>> ListByCemeteryAsync(Guid cemeteryId, CancellationToken cancellationToken) =>
        await db.GraveSites.Where(entity => entity.CemeteryId == cemeteryId).OrderBy(entity => entity.Code).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<GraveSite>> ListOpenInSectionAsync(Guid sectionId, CancellationToken cancellationToken) =>
        await db.GraveSites.Where(entity => entity.SectionId == sectionId && !entity.Closed).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<int> CountGraveSitesAsync(CancellationToken cancellationToken) => db.GraveSites.CountAsync(cancellationToken);

    public async Task<int> NextSequenceAsync(Guid cemeteryId, CancellationToken cancellationToken)
    {
        var count = await db.GraveSites.CountAsync(entity => entity.CemeteryId == cemeteryId, cancellationToken).ConfigureAwait(false);
        return count + 1;
    }

    public async Task<IReadOnlyList<string>> ListGraveSiteCodesAsync(Guid cemeteryId, CancellationToken cancellationToken) =>
        await db.GraveSites.Where(entity => entity.CemeteryId == cemeteryId).Select(entity => entity.Code).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<string>> ListRowCodesAsync(Guid sectionId, Guid? rowId, CancellationToken cancellationToken) =>
        await db.GraveSites.Where(entity => entity.SectionId == sectionId && entity.RowId == rowId).Select(entity => entity.Code).ToListAsync(cancellationToken).ConfigureAwait(false);
}
