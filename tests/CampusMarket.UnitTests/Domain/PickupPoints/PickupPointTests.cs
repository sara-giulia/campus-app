using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.PickupPoints;

namespace CampusMarket.UnitTests.Domain.PickupPoints;

public class PickupPointTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Given_ValidData_When_Creating_Then_ReturnsActivePickupPointWithTrimmedName()
    {
        var result = PickupPoint.Create("  Biblioteca Centrală  ", PickupPointKind.Library, 45.75, 21.23, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.Name.Should().Be("Biblioteca Centrală");
        result.Value.Kind.Should().Be(PickupPointKind.Library);
        result.Value.Latitude.Should().Be(45.75);
        result.Value.Longitude.Should().Be(21.23);
        result.Value.IsActive.Should().BeTrue();
        result.Value.CreatedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_IsActiveFalse_When_Creating_Then_ReturnsInactivePickupPoint()
    {
        var result = PickupPoint.Create("Căminul 1", PickupPointKind.Dorm, 45.75, 21.23, Now, isActive: false);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsActive.Should().BeFalse();
        result.Value.Name.Should().Be("Căminul 1");
        result.Value.Kind.Should().Be(PickupPointKind.Dorm);
    }

    [Fact]
    public void Given_NameOfExactlyMaxLength_When_Creating_Then_Succeeds()
    {
        var name = new string('a', PickupPoint.MaxNameLength);

        var result = PickupPoint.Create(name, PickupPointKind.Library, 45.0, 21.0, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be(name);
    }

    [Fact]
    public void Given_NameOfMaxLengthWithSpacesAround_When_Creating_Then_Succeeds()
    {
        var name = new string('a', PickupPoint.MaxNameLength);

        var result = PickupPoint.Create("  " + name + "  ", PickupPointKind.Library, 45.0, 21.0, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be(name);
    }

    [Fact]
    public void Given_NameTooLong_When_Creating_Then_ReturnsNameTooLong()
    {
        var name = new string('a', PickupPoint.MaxNameLength + 1);

        var result = PickupPoint.Create(name, PickupPointKind.Library, 45.0, 21.0, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.NameTooLong");
        result.Error.Message.Should().Be($"Name must have at most {PickupPoint.MaxNameLength} characters.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyName_When_Creating_Then_ReturnsNameEmpty(string? name)
    {
        var result = PickupPoint.Create(name, PickupPointKind.Library, 45.0, 21.0, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.NameEmpty");
        result.Error.Message.Should().Be("Name must not be empty.");
    }

    [Fact]
    public void Given_UndefinedKind_When_Creating_Then_ReturnsKindInvalid()
    {
        var result = PickupPoint.Create("Library", (PickupPointKind)99, 45.0, 21.0, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.KindInvalid");
        result.Error.Message.Should().Be("Unknown pickup point kind.");
    }

    [Theory]
    [InlineData(-90.1)]
    [InlineData(90.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Given_InvalidLatitude_When_Creating_Then_ReturnsLatitudeInvalid(double latitude)
    {
        var result = PickupPoint.Create("Library", PickupPointKind.Library, latitude, 21.0, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.LatitudeInvalid");
        result.Error.Message.Should().Be("Latitude must be between -90 and 90.");
    }

    [Theory]
    [InlineData(-90.0)]
    [InlineData(90.0)]
    [InlineData(0.0)]
    public void Given_LatitudeAtBoundary_When_Creating_Then_Succeeds(double latitude)
    {
        var result = PickupPoint.Create("Library", PickupPointKind.Library, latitude, 21.0, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Latitude.Should().Be(latitude);
    }

    [Theory]
    [InlineData(-180.1)]
    [InlineData(180.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Given_InvalidLongitude_When_Creating_Then_ReturnsLongitudeInvalid(double longitude)
    {
        var result = PickupPoint.Create("Library", PickupPointKind.Library, 45.0, longitude, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.LongitudeInvalid");
        result.Error.Message.Should().Be("Longitude must be between -180 and 180.");
    }

    [Theory]
    [InlineData(-180.0)]
    [InlineData(180.0)]
    [InlineData(0.0)]
    public void Given_LongitudeAtBoundary_When_Creating_Then_Succeeds(double longitude)
    {
        var result = PickupPoint.Create("Library", PickupPointKind.Library, 45.0, longitude, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Longitude.Should().Be(longitude);
    }

    [Fact]
    public void Given_UndefinedKindAndEmptyName_When_Creating_Then_ReturnsKindInvalid()
    {
        var result = PickupPoint.Create("", (PickupPointKind)99, 45.0, 21.0, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.KindInvalid");
    }

    [Fact]
    public void Given_EmptyNameAndInvalidLatitude_When_Creating_Then_ReturnsNameEmpty()
    {
        var result = PickupPoint.Create("", PickupPointKind.Library, 91.0, 21.0, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.NameEmpty");
    }

    [Fact]
    public void Given_InvalidLatitudeAndInvalidLongitude_When_Creating_Then_ReturnsLatitudeInvalid()
    {
        var result = PickupPoint.Create("Library", PickupPointKind.Library, 91.0, 181.0, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PickupPoint.LatitudeInvalid");
    }

    [Fact]
    public void Given_ActivePickupPoint_When_Updating_Then_StoresTrimmedValuesAndReturnsSameInstance()
    {
        var point = PickupPoint.Create("Old", PickupPointKind.Dorm, 45.0, 21.0, Now).Value;

        var result = point.Update("  New  ", PickupPointKind.Faculty, 46.0, 22.0, false);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(point);
        point.Name.Should().Be("New");
        point.Kind.Should().Be(PickupPointKind.Faculty);
        point.Latitude.Should().Be(46.0);
        point.Longitude.Should().Be(22.0);
        point.IsActive.Should().BeFalse();
        point.CreatedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_PickupPoint_When_UpdatingWithInvalidLatitude_Then_ReturnsLatitudeInvalidAndChangesNothing()
    {
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.0, 21.0, Now).Value;

        var result = point.Update("New name", PickupPointKind.Faculty, 91.0, 22.0, false);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.LatitudeInvalid");
        result.Error.Message.Should().Be("Latitude must be between -90 and 90.");
        point.Name.Should().Be("Library");
        point.Kind.Should().Be(PickupPointKind.Library);
        point.Latitude.Should().Be(45.0);
        point.Longitude.Should().Be(21.0);
        point.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Given_PickupPoint_When_UpdatingWithEmptyName_Then_ReturnsNameEmptyAndChangesNothing()
    {
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.0, 21.0, Now).Value;

        var result = point.Update("  ", PickupPointKind.Faculty, 46.0, 22.0, false);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PickupPoint.NameEmpty");
        result.Error.Message.Should().Be("Name must not be empty.");
        point.Name.Should().Be("Library");
        point.Kind.Should().Be(PickupPointKind.Library);
        point.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Given_ActivePickupPoint_When_CheckingAcceptsListings_Then_ReturnsNull()
    {
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.0, 21.0, Now).Value;

        var error = point.CheckAcceptsListings();

        error.Should().BeNull();
    }

    [Fact]
    public void Given_InactivePickupPoint_When_CheckingAcceptsListings_Then_ReturnsInactive()
    {
        var point = PickupPoint.Create("Library", PickupPointKind.Library, 45.0, 21.0, Now, isActive: false).Value;

        var error = point.CheckAcceptsListings();

        error.Should().NotBeNull();
        error!.Type.Should().Be(ErrorType.Validation);
        error.Code.Should().Be("PickupPoint.Inactive");
        error.Message.Should().Be("The pickup point 'Library' is not active, a listing cannot be put in it.");
    }

    [Fact]
    public void Given_Id_When_BuildingNotFound_Then_ReturnsNotFoundErrorWithId()
    {
        var id = new Guid("11111111-1111-1111-1111-111111111111");

        var error = PickupPoint.NotFound(id);

        error.Type.Should().Be(ErrorType.NotFound);
        error.Code.Should().Be("PickupPoint.NotFound");
        error.Message.Should().Be($"Pickup point '{id}' was not found.");
    }

    [Fact]
    public void Given_TwoCreateCalls_When_Creating_Then_IdsDiffer()
    {
        var first = PickupPoint.Create("Library", PickupPointKind.Library, 45.0, 21.0, Now).Value;
        var second = PickupPoint.Create("Library", PickupPointKind.Library, 45.0, 21.0, Now).Value;

        first.Id.Should().NotBe(second.Id);
    }
}
