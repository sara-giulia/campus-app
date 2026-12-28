using CampusMarket.Api.Features.Listings.CreateListing;
using CampusMarket.Api.Features.Listings.DeleteListing;
using CampusMarket.Api.Features.Listings.GetListingById;
using CampusMarket.Api.Features.Listings.GetListingDuplicates;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Features.Listings.UpdateListing;
using CampusMarket.Api.Features.Listings.PublishListing;
using CampusMarket.Api.Features.Listings.ReserveListing;
using CampusMarket.Api.Features.Listings.CancelReservation;
using CampusMarket.Api.Features.Listings.ConfirmPickup;
using CampusMarket.Api.Features.Listings.ConfirmSale;
using CampusMarket.Api.Features.Listings.GeneratePickupToken;
using CampusMarket.Api.Features.Listings.SuggestPrice;
using CampusMarket.Api.Features.Listings.SuggestCategory;
using CampusMarket.Api.Features.Listings.SuggestPhotoCategory;
using CampusMarket.Api.Features.Listings.GetSimilarListings;
using CampusMarket.Api.Features.Listings.SearchByPhoto;
using CampusMarket.Api.Features.Listings.GetListingShare;
using CampusMarket.Api.Features.Listings.GetListingOgImage;
using CampusMarket.Api.Features.Listings.RenewListing;
using CampusMarket.Api.Features.Payments.PromoteListing;

namespace CampusMarket.Api.Features.Listings;

public static class ListingsEndpoints
{
    public static IEndpointRouteBuilder MapListingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/listings");   // => /api/v1/listings

        CreateListingEndpoint.Map(group);
        GetListingByIdEndpoint.Map(group);
        GetListingTranslationEndpoint.Map(group);
        GetListingsEndpoint.Map(group);
        UpdateListingEndpoint.Map(group);
        DeleteListingEndpoint.Map(group);
        PublishListingEndpoint.Map(group);
        RenewListingEndpoint.Map(group);
        ReserveListingEndpoint.Map(group);
        CancelReservationEndpoint.Map(group);
        ConfirmSaleEndpoint.Map(group);
        GeneratePickupTokenEndpoint.Map(group);
        ConfirmPickupEndpoint.Map(group);
        SuggestPriceEndpoint.Map(group);
        SuggestCategoryEndpoint.Map(group);
        SuggestPhotoCategoryEndpoint.Map(group);
        GetSimilarListingsEndpoint.Map(group);
        SearchByPhotoEndpoint.Map(group);
        GetListingDuplicatesEndpoint.Map(group);
        GetListingShareEndpoint.Map(group);
        GetListingOgEndpoint.Map(group);
        GetListingOgImageEndpoint.Map(group);
        PromoteListingEndpoint.Map(group);

        return app;
    }
}