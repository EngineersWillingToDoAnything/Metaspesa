# Backend test conventions

- Use Arrange, Act, Assert. Give each test one behavior and one assertion.
- Keep xUnit theories to at most two parameters. Use named facts when cases need distinct setup or expectations.
- Test value-object invariants through the value object's public API. Test how aggregates apply and restore values through aggregate operations and named queries.

The architecture suite checks theory signatures. Remove a baseline entry when its existing theory is simplified or deleted.
