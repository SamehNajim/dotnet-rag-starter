# API design rules

These rules apply to every HTTP API, internal or public.

## Resources

Use plural nouns in paths and lowercase words joined by hyphens. Nest at most one level deep.

## Pagination

List endpoints use cursor pagination. The page size defaults to 50 and is capped at 200. Offset pagination is not used, because rows inserted during paging shift the results.

## Errors

Errors follow RFC 9457 problem details with an added `code` field. Never return a stack trace.

## Breaking changes

Removing a field, renaming it or making an optional input required is a breaking change. It needs a new major version and twelve months of notice.
