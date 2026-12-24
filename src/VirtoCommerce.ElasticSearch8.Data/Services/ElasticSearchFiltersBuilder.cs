using System;
using System.Collections.Generic;
using System.Linq;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Mapping;
using Elastic.Clients.Elasticsearch.QueryDsl;
using VirtoCommerce.ElasticSearch8.Core.Services;
using VirtoCommerce.ElasticSearch8.Data.Extensions;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.SearchModule.Core.Model;

namespace VirtoCommerce.ElasticSearch8.Data.Services
{
    public class ElasticSearchFiltersBuilder : IElasticSearchFiltersBuilder
    {
        public virtual Query GetFilterQuery(IFilter filter, IDictionary<PropertyName, IProperty> availableFields)
        {
            Query result = null;

            switch (filter)
            {
                case IdsFilter idsFilter:
                    if (CanCreateIdsFilter(idsFilter))
                    {
                        result = CreateIdsFilter(RemoveNullValues(idsFilter));
                    }

                    break;

                case TermFilter termFilter:
                    if (CanCreateTermFilter(termFilter))
                    {
                        var termFilterWithoutNulls = RemoveNullValues(termFilter);
                        result = HasWildcardValue(termFilterWithoutNulls)
                            ? CreateWildcardTermFilter(termFilterWithoutNulls, availableFields)
                            : CreateTermFilter(termFilterWithoutNulls, availableFields);
                    }

                    break;

                case RangeFilter rangeFilter:
                    if (CanCreateRangeFilter(rangeFilter))
                    {
                        result = CreateRangeFilter(rangeFilter, availableFields);
                    }

                    break;

                case GeoDistanceFilter geoDistanceFilter:
                    if (CanCreateGeoDistanceFilter(geoDistanceFilter))
                    {
                        result = CreateGeoDistanceFilter(geoDistanceFilter);
                    }

                    break;

                case WildCardTermFilter wildcardTermFilter:
                    if (CanCreateWildcardTermFilter(wildcardTermFilter))
                    {
                        result = CreateWildcardTermFilter(wildcardTermFilter);
                    }

                    break;

                case NotFilter notFilter:
                    result = CreateNotFilter(notFilter, availableFields);
                    break;

                case AndFilter andFilter:
                    result = CreateAndFilter(andFilter, availableFields);
                    break;

                case OrFilter orFilter:
                    result = CreateOrFilter(orFilter, availableFields);
                    break;
            }

            return result;
        }

        protected virtual bool HasWildcardValue(TermFilter termFilter)
        {
            return termFilter.Values is { Count: 1 } &&
                   termFilter.Values.Any(v => v.Contains('*') || v.Contains('?'));
        }

        protected virtual IdsQuery CreateIdsFilter(IdsFilter idsFilter)
        {
            IdsQuery result = null;

            if (idsFilter?.Values != null)
            {
                result = new IdsQuery { Values = new Ids(idsFilter.Values.Select(id => new Id(id))) };
            }

            return result;
        }

        protected virtual TermsQuery CreateTermFilter(TermFilter termFilter, IDictionary<PropertyName, IProperty> availableFields)
        {
            FieldValue[] termValues;

            var property = availableFields.Where(x => x.Key.Name.EqualsIgnoreCase(termFilter.FieldName)).Select(x => x.Value).FirstOrDefault();
            if (property?.Type.EqualsIgnoreCase(nameof(FieldType.Boolean)) == true)
            {
                termValues = termFilter.Values.Select(v => v switch
                {
                    "1" => "true",
                    "0" => "false",
                    _ => FieldValue.String(v.ToLowerInvariant()),
                }).ToArray();
            }
            else if (property?.Type.EqualsIgnoreCase(nameof(FieldType.Date)) == true)
            {
                termValues = termFilter.Values.Select(FieldValue.String).ToArray();
            }
            else
            {
                termValues = termFilter.Values.Select(x => FieldValue.String(x.ToLowerInvariant())).ToArray();
            }

            return new TermsQuery
            {
                Field = termFilter.FieldName.ToElasticFieldName(),
                Terms = new TermsQueryField(termValues),
            };
        }

        protected virtual Query CreateRangeFilter(RangeFilter rangeFilter, IDictionary<PropertyName, IProperty> availableFields)
        {
            Query result = null;

            var fieldName = rangeFilter.FieldName.ToElasticFieldName();
            var property = availableFields.Where(x => x.Key.Name.EqualsIgnoreCase(rangeFilter.FieldName)).Select(x => x.Value).FirstOrDefault();

            if (property?.Type.EqualsIgnoreCase(nameof(FieldType.Date)) == true)
            {
                foreach (var value in rangeFilter.Values)
                {
                    result |= CreateDateRangeQuery(fieldName, value);
                }
            }
            else
            {
                foreach (var value in rangeFilter.Values)
                {
                    result |= CreateNumberRangeQuery(fieldName, value);
                }
            }

            return result;
        }

        protected virtual NumberRangeQuery CreateNumberRangeQuery(string fieldName, RangeFilterValue value)
        {
            var lower = default(double?);
            if (!string.IsNullOrEmpty(value.Lower) && double.TryParse(value.Lower, out var lowerParsed))
            {
                lower = lowerParsed;
            }

            var upper = default(double?);
            if (!string.IsNullOrEmpty(value.Upper) && double.TryParse(value.Upper, out var upperParsed))
            {
                upper = upperParsed;
            }

            var rangeQuery = new NumberRangeQuery(fieldName);

            if (value.IncludeLower)
            {
                rangeQuery.Gte = lower;
            }
            else
            {
                rangeQuery.Gt = lower;
            }

            if (value.IncludeUpper)
            {
                rangeQuery.Lte = upper;
            }
            else
            {
                rangeQuery.Lt = upper;
            }

            return rangeQuery;
        }

        protected virtual DateRangeQuery CreateDateRangeQuery(string fieldName, RangeFilterValue value)
        {
            var termRangeQuery = new DateRangeQuery(fieldName);

            var lower = default(DateTime?);
            if (!string.IsNullOrEmpty(value.Lower) && DateTime.TryParse(value.Lower, out var lowerParsed))
            {
                lower = lowerParsed;
            }

            var upper = default(DateTime?);
            if (!string.IsNullOrEmpty(value.Upper) && DateTime.TryParse(value.Upper, out var upperParsed))
            {
                upper = upperParsed;
            }

            if (value.IncludeLower)
            {
                termRangeQuery.Gte = lower;
            }
            else
            {
                termRangeQuery.Gt = lower;
            }

            if (value.IncludeUpper)
            {
                termRangeQuery.Lte = upper;
            }
            else
            {
                termRangeQuery.Lt = upper;
            }

            return termRangeQuery;
        }

        protected virtual GeoDistanceQuery CreateGeoDistanceFilter(GeoDistanceFilter geoDistanceFilter)
        {
            return new GeoDistanceQuery
            {
                Field = geoDistanceFilter.FieldName.ToElasticFieldName(),
                Location = geoDistanceFilter.Location.ToGeoLocation(),
                Distance = $"{geoDistanceFilter.Distance}km", //example: "200km"
            };
        }

        protected virtual Query CreateWildcardTermFilter(TermFilter termFilter, IDictionary<PropertyName, IProperty> availableFields)
        {
            var wildcardValues = termFilter.Values.First();

            var wildcardTermFilter = new WildCardTermFilter
            {
                FieldName = termFilter.FieldName,
                Value = wildcardValues,
            };

            return CreateWildcardTermFilter(wildcardTermFilter);
        }

        protected virtual Query CreateWildcardTermFilter(WildCardTermFilter wildcardTermFilter)
        {
            return new WildcardQuery(wildcardTermFilter.FieldName.ToElasticFieldName())
            {
                Value = wildcardTermFilter.Value,
            };
        }

        protected virtual Query CreateNotFilter(NotFilter notFilter, IDictionary<PropertyName, IProperty> availableFields)
        {
            Query result = null;

            if (notFilter?.ChildFilter != null)
            {
                var query = GetFilterQuery(notFilter.ChildFilter, availableFields);
                if (query != null)
                {
                    result = !query;
                }
            }

            return result;
        }

        protected virtual Query CreateAndFilter(AndFilter andFilter, IDictionary<PropertyName, IProperty> availableFields)
        {
            Query result = null;

            if (andFilter?.ChildFilters != null)
            {
                foreach (var childQuery in andFilter.ChildFilters)
                {
                    var query = GetFilterQuery(childQuery, availableFields);
                    if (query != null)
                    {
                        result &= query;
                    }
                }
            }

            return result;
        }

        protected virtual Query CreateOrFilter(OrFilter orFilter, IDictionary<PropertyName, IProperty> availableFields)
        {
            Query result = null;

            if (orFilter?.ChildFilters != null)
            {
                foreach (var childQuery in orFilter.ChildFilters)
                {
                    var query = GetFilterQuery(childQuery, availableFields);
                    if (query != null)
                    {
                        result |= query;
                    }
                }
            }

            return result;
        }

        private static bool CanCreateIdsFilter(IdsFilter idsFilter) => idsFilter?.Values?.Count > 0;

        private static bool CanCreateTermFilter(TermFilter termFilter) => termFilter?.Values?.Count > 0;

        private static bool CanCreateRangeFilter(RangeFilter rangeFilter) => rangeFilter?.Values?.Count > 0;

        private static bool CanCreateGeoDistanceFilter(GeoDistanceFilter geoDistanceFilter) => geoDistanceFilter.Location != null;

        private static bool CanCreateWildcardTermFilter(WildCardTermFilter wildcardTermFilter) => wildcardTermFilter.Value != null;

        private static TermFilter RemoveNullValues(TermFilter filter)
        {
            if (!filter.Values.Contains(null))
            {
                return filter;
            }

            var result = (TermFilter)filter.Clone();
            result.Values = filter.Values.Where(x => x != null).ToList();

            return result;
        }

        private static IdsFilter RemoveNullValues(IdsFilter filter)
        {
            if (!filter.Values.Contains(null))
            {
                return filter;
            }

            var result = (IdsFilter)filter.Clone();
            result.Values = filter.Values.Where(x => x != null).ToList();

            return result;
        }
    }
}
