using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AutoFixture;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Mapping;
using Elastic.Transport;
using FluentAssertions;
using VirtoCommerce.ElasticSearch8.Data.Services;
using VirtoCommerce.SearchModule.Core.Model;
using Xunit;

namespace VirtoCommerce.ElasticSearch8.Tests.Unit
{
    [Trait("Category", "Unit")]
    public class ElasticSearchRequestBuilderTests
    {
        private static ElasticSearchFiltersBuilder Target => new ElasticSearchFiltersBuilder();
        private readonly Fixture _fixture = new();

        [Theory]
        [InlineData("0", "false")]
        [InlineData("1", "true")]
        [InlineData("false", "false")]
        [InlineData("true", "true")]
        [InlineData("tRuE", "true")]
        [InlineData("FaLsE", "false")]
        public void CreateTermFilter_BooleanAggregate_ShouldCreateCorrectValues(string filterValue, string convertedValue)
        {
            // Arrange
            var fieldName = _fixture.Create<string>();

            var termFilter = new TermFilter
            {
                Values = new[] { filterValue },
                FieldName = fieldName
            };

            var booleanPropertyMock = new BooleanProperty();

            var availableFields = new Properties(new Dictionary<PropertyName, IProperty>
            {
                { fieldName, booleanPropertyMock }
            });

            // Act
            var result = Target.GetFilterQuery(termFilter, availableFields);

            // Assert
            var termsQuery = result.Terms;

            termsQuery.Terms.Match(x =>
            {
                var termsValue = x.FirstOrDefault();
                termsValue.Value.Should().Be(convertedValue);
            }, _ => Assert.Fail("Should not run."));
        }

        [Theory]
        [InlineData(new string[] { null }, new string[0])]
        [InlineData(new[] { null, "a" }, new[] { "a" })]
        public void CreateTermFilter_NullValues_ShouldBeDropped(string[] filterValues, string[] expectedValues)
        {
            // Arrange
            var fieldName = _fixture.Create<string>();

            var termFilter = new TermFilter
            {
                Values = filterValues,
                FieldName = fieldName
            };

            var availableFields = new Properties(new Dictionary<PropertyName, IProperty>
            {
                { fieldName, new KeywordProperty() }
            });

            // Act
            var result = Target.GetFilterQuery(termFilter, availableFields);

            // Assert
            // An all-null list must not become a null query: that means "no filter" and returns every record.
            result.Should().NotBeNull();

            var termsQuery = result.Terms;
            termsQuery.Should().NotBeNull();

            object[] actualValues = null;
            termsQuery.Terms.Match(x =>
            {
                actualValues = x.Select(v => v.Value).ToArray();
            }, _ => Assert.Fail("Should not run."));

            actualValues.Should().Equal(expectedValues);
            // The caller may share one filter between the query and the aggregations.
            termFilter.Values.Should().Equal(filterValues);
        }

        [Fact]
        public void CreateIdsFilter_OnlyNullValues_ShouldMatchNothing()
        {
            // Arrange
            var idsFilter = new IdsFilter
            {
                Values = [null]
            };

            // Act
            var result = Target.GetFilterQuery(idsFilter, new Properties());

            // Assert
            result.Should().NotBeNull();

            var idsQuery = result.Ids;
            idsQuery.Should().NotBeNull();

            using var stream = new MemoryStream();
            var client = new ElasticsearchClient(new ElasticsearchClientSettings(new InMemoryRequestInvoker()));
            client.RequestResponseSerializer.Serialize(idsQuery, stream);

            using var json = JsonDocument.Parse(stream.ToArray());
            json.RootElement.GetProperty("values").EnumerateArray().Should().BeEmpty();
            idsFilter.Values.Should().Equal([null]);
        }

        [Fact]
        public void CreateTermFilter_NullBesideWildcard_ShouldStayWildcard()
        {
            // Arrange
            var fieldName = _fixture.Create<string>();

            var termFilter = new TermFilter
            {
                Values = [null, "a*"],
                FieldName = fieldName
            };

            var availableFields = new Properties(new Dictionary<PropertyName, IProperty>
            {
                { fieldName, new KeywordProperty() }
            });

            // Act
            var result = Target.GetFilterQuery(termFilter, availableFields);

            // Assert
            result.Should().NotBeNull();

            var wildcardQuery = result.Wildcard;
            wildcardQuery.Should().NotBeNull();
            wildcardQuery.Value.Should().Be("a*");
        }
    }
}
