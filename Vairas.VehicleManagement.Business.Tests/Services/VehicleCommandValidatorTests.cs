namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class VehicleCommandValidatorTests : BusinessTestBase
{
    [TestCase("")]
    [TestCase("short")]
    [TestCase("bad key with spaces")]
    public void Invalid_keys_fail_validation(string key)
    {
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.RequireIdempotencyKey(key));
    }

    [TestCase(1885)]
    [TestCase(2030)]
    public void Year_is_a_technical_validation_not_an_invented_legal_rule(short year)
    {
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.RequireVehicleDetails(year, Transmission.Manual, Clock.GetUtcNow())
        );
    }

    [Test]
    public void Collections_and_identifiers_reject_ambiguous_inputs()
    {
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.RequireId(Guid.Empty));
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeCountryCode("123"));
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.NormalizeCategories(["B", "b"], Catalogue.Object)
        );
        Assert.Throws<UnprocessableEntityException>(() =>
            VehicleCommandValidator.NormalizeCategories(["UNKNOWN"], Catalogue.Object)
        );
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeText("\n", 100));
        Assert.ThrowsAsync<BadRequestException>(() =>
            Service.ReplaceTeacherAssignmentsAsync(
                TestData.TeachersCommand(School, Guid.NewGuid(), 1, [Teacher, Teacher]),
                Actor,
                default
            )
        );
    }

    [Test]
    public void Non_empty_identifier_is_accepted()
    {
        Assert.DoesNotThrow(() => VehicleCommandValidator.RequireId(Guid.NewGuid()));
    }

    [TestCase(8)]
    [TestCase(128)]
    public void Idempotency_key_of_a_length_within_the_limits_is_accepted(int length)
    {
        var key = new string('k', length);

        Assert.That(VehicleCommandValidator.RequireIdempotencyKey(key), Is.EqualTo(key));
    }

    [TestCase(7)]
    [TestCase(129)]
    public void Idempotency_key_of_a_length_outside_the_limits_is_rejected(int length)
    {
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.RequireIdempotencyKey(new string('k', length))
        );
    }

    [TestCase(null)]
    [TestCase("key-with-ž-letter")]
    public void Idempotency_key_must_be_printable_ascii(string? key)
    {
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.RequireIdempotencyKey(key!));
    }

    [Test]
    public void Idempotency_key_may_use_every_printable_ascii_character()
    {
        Assert.DoesNotThrow(() => VehicleCommandValidator.RequireIdempotencyKey("!key~{}[]-_.:/"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Revision_below_one_is_rejected(long revision)
    {
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.RequireRevision(revision));
    }

    [Test]
    public void Expected_revision_must_be_the_current_one()
    {
        Assert.DoesNotThrow(() => VehicleCommandValidator.RequireCurrentRevision(3, 3));
        var stale = Assert.Throws<ConflictException>(() => VehicleCommandValidator.RequireCurrentRevision(2, 3));
        Assert.That(stale!.Message, Is.EqualTo(ErrorMessages.RevisionConflict));
    }

    [Test]
    public void Expected_revision_below_one_is_a_bad_request_not_a_conflict()
    {
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.RequireCurrentRevision(0, 3));
    }

    [Test]
    public void Text_is_trimmed()
    {
        Assert.That(VehicleCommandValidator.NormalizeText("  Next model \t", 10), Is.EqualTo("Next model"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("line\nbreak")]
    [TestCase("eleven char")]
    public void Text_that_is_blank_too_long_or_has_control_characters_is_rejected(string? text)
    {
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeText(text, 10));
    }

    [Test]
    public void Text_as_long_as_the_limit_is_accepted()
    {
        Assert.That(VehicleCommandValidator.NormalizeText("ten chars!", 10), Is.EqualTo("ten chars!"));
    }

    [Test]
    public void Country_code_is_trimmed_and_upper_cased()
    {
        Assert.That(VehicleCommandValidator.NormalizeCountryCode(" lt "), Is.EqualTo("LT"));
    }

    [TestCase("L")]
    [TestCase("LTU")]
    [TestCase("L1")]
    [TestCase("ŽŽ")]
    [TestCase("")]
    public void Country_code_must_be_two_latin_letters(string code)
    {
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeCountryCode(code));
    }

    [Test]
    public void Registration_number_is_trimmed_and_upper_cased()
    {
        Assert.That(VehicleCommandValidator.NormalizeRegistrationNumber(" abc 123 "), Is.EqualTo("ABC 123"));
    }

    [Test]
    public void Registration_number_longer_than_the_column_is_rejected()
    {
        Assert.DoesNotThrow(() =>
            VehicleCommandValidator.NormalizeRegistrationNumber(
                new string('A', VehicleMetadata.RegistrationNumberMaxLength)
            )
        );
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.NormalizeRegistrationNumber(
                new string('A', VehicleMetadata.RegistrationNumberMaxLength + 1)
            )
        );
    }

    [Test]
    public void Manufacturer_and_model_keep_their_case_and_are_limited_to_the_column()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VehicleCommandValidator.NormalizeManufacturer(" Factory "), Is.EqualTo("Factory"));
            Assert.That(VehicleCommandValidator.NormalizeModel(" Next "), Is.EqualTo("Next"));
        });
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.NormalizeManufacturer(new string('m', VehicleMetadata.ManufacturerMaxLength + 1))
        );
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.NormalizeModel(new string('m', VehicleMetadata.ModelMaxLength + 1))
        );
    }

    [Test]
    public void Category_code_is_trimmed_upper_cased_and_limited_to_the_column()
    {
        Assert.That(VehicleCommandValidator.NormalizeCategoryCode(" be "), Is.EqualTo("BE"));
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.NormalizeCategoryCode(
                new string('C', VehicleCategoryMetadata.CategoryCodeMaxLength + 1)
            )
        );
    }

    [Test]
    public void Categories_are_upper_cased_and_sorted()
    {
        Assert.That(
            VehicleCommandValidator.NormalizeCategories([" be", "b "], Catalogue.Object),
            Is.EqualTo(new[] { "B", "BE" })
        );
    }

    [Test]
    public void Categories_must_be_given()
    {
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeCategories(null, Catalogue.Object));
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeCategories([], Catalogue.Object));
    }

    [Test]
    public void Categories_beyond_the_limit_are_rejected_before_the_catalogue_is_consulted()
    {
        var tooMany = Enumerable.Range(0, 33).Select(number => $"C{number}").ToArray();

        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.NormalizeCategories(tooMany, Catalogue.Object)
        );
        Catalogue.Verify(x => x.Contains(It.IsAny<string>()), Times.Never);
    }

    [Test]
    public void Category_outside_the_catalogue_is_a_business_rule_violation()
    {
        var refused = Assert.Throws<UnprocessableEntityException>(() =>
            VehicleCommandValidator.NormalizeCategories(["B", "C"], Catalogue.Object)
        );

        Assert.That(refused!.Message, Is.EqualTo(ErrorMessages.CategoryNotSupported));
    }

    [Test]
    public void Teacher_identifiers_are_sorted()
    {
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());

        Assert.That(
            VehicleCommandValidator.NormalizeTeacherIds([first, second]),
            Is.EqualTo(new[] { first, second }.Order())
        );
    }

    [Test]
    public void Empty_teacher_list_is_valid()
    {
        Assert.That(VehicleCommandValidator.NormalizeTeacherIds([]), Is.Empty);
    }

    [Test]
    public void Teacher_list_must_be_given_distinct_and_without_empty_identifiers()
    {
        var teacherId = Guid.NewGuid();

        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeTeacherIds(null));
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeTeacherIds([teacherId, teacherId]));
        Assert.Throws<BadRequestException>(() => VehicleCommandValidator.NormalizeTeacherIds([teacherId, Guid.Empty]));
    }

    [Test]
    public void Teacher_list_is_limited_to_one_hundred()
    {
        var limit = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToArray();

        Assert.DoesNotThrow(() => VehicleCommandValidator.NormalizeTeacherIds(limit));
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.NormalizeTeacherIds([.. limit, Guid.NewGuid()])
        );
    }

    [TestCase(1886)]
    [TestCase(2027)]
    public void Year_from_the_first_automobile_to_the_next_model_year_is_accepted(short year)
    {
        Assert.DoesNotThrow(() =>
            VehicleCommandValidator.RequireVehicleDetails(year, Transmission.Automatic, Clock.GetUtcNow())
        );
    }

    [Test]
    public void Year_after_the_next_model_year_is_rejected()
    {
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.RequireVehicleDetails(2028, Transmission.Manual, Clock.GetUtcNow())
        );
    }

    [Test]
    public void Unknown_transmission_is_rejected()
    {
        Assert.Throws<BadRequestException>(() =>
            VehicleCommandValidator.RequireVehicleDetails(2020, (Transmission)7, Clock.GetUtcNow())
        );
    }
}
