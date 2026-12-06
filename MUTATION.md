# Mutation testing (Stryker.NET)

Coverage shows which lines the tests run. Mutation testing shows whether the tests really check those lines: Stryker changes the code on purpose (for example `>` into `>=`) and runs the unit tests again. If a test fails, the mutant is **killed**; if every test still passes, the mutant **survived**, and a test is missing or too weak.

## How to run it

```
dotnet tool install -g dotnet-stryker
cd tests/CampusMarket.UnitTests
dotnet stryker
```


`tests/CampusMarket.UnitTests/stryker-config.json` limits the mutations to `Domain/` and the handlers (`Features/**/*Handler.cs`), the same files as the coverage target. Endpoints, `Infrastructure/` and `Program.cs` are covered by the integration tests, not by unit tests.

The HTML report is in `mutation-report/mutation-report.html`. `StrykerOutput/` is in `.gitignore`.

## Result

| | Week 4 | Week 5 | Week 6 |
|---|---|---|---|
| **Mutation score** | 82.13% | **100%** | **100%** |
| Killed | 193 | 326 | 2742 |
| Survived | 42 | 0 | 0 |
| No coverage | 0 | 0 | 0 |

The week 6 scope is larger: all handlers under `Features/**/*Handler.cs` and all of `Domain/` are now mutated (over 9000 generated mutants; 2743 reach the unit tests after the coverage and ignore filters).

## How the surviving mutants were killed

The tests were generated with the unit-testing skill (section "Feature: Surviving mutants"). Production code did not change its behaviour; only `// Stryker disable` comments were added on equivalent mutants.

| Group | Mutants | How |
|---|---|---|
| Error messages replaced with `""` | 47 | every failure test also checks `Error.Message`; the `Result` tests check the exception message |
| `repository.Update(...)` removed in UpdateListing, UpdateMember, PublishListing, CancelReservation | 4 | the fake repositories count `Update` calls; each success test checks the count is 1 |
| Length limits (`>` into `>=`, `<` into `<=`) in `Listing` and `Member` | 3 | a title of exactly 100 characters, a name of exactly 2 and of exactly 100 characters are accepted |
| `\|\|` into `&&` in `LoginHandler` | 1 | an empty password with a valid email returns `Auth.InvalidCredentials` without calling the password hasher |
| `ThenBy` into `ThenByDescending` in `GetMyReservationsHandler` | 1 | two reservations made at the same time come back ordered by id |
| Each refusal word in `IllustrationPrompt.Refusals` replaced with `""` | 5 | a short answer with only that refusal word (`sorry buddy`, `cannot continue`, `can't stop now`, `i agree with that`, `i'm here right now`) returns null |
| `"cu"` in `IllustrationPrompt.Joins` replaced with `""` | 1 | `Laptop cu mouse` returns `a laptop and a computer mouse`, which only happens when `cu` is kept as a join word |
| `"de"` filter in `IllustrationPrompt.Words` replaced with `""` | 1 | `Incarcator de telefon` returns `a phone charger`, which needs the two-word match that only fires once `de` is dropped |
| `?? Validate(...) ?? CheckHasCategory(...)` swapped in `TrainingExample.RelabelCategory` | 1 | a draft whose category was cleared and relabelled with an empty seller id returns `CreatedByEmpty`, not `NoCategory` |
| `activeReservations.Count == 0` replaced with `false` in `GetMyListingsHandler` | 1 | the fake conversation repository counts `GetForMemberAsync` calls; the handler must not fetch conversations when no listing is reserved |

## Equivalent mutants

Nine mutants cannot be killed by any test, because they do not change the behaviour. They are marked in the code with `// Stryker disable` and the reason:

- `Listing.cs`: `Title = string.Empty` — the factories always set `Title`, so the default value is never observable.
- `Member.cs`: `Name = string.Empty` — the factories always set `Name`, so the default value is never observable.
- `IllustrationPrompt.SubjectOf`: `var joined = false` — `AddNoun` short-circuits on `nouns.Count == 0` and returns `false`, so the initial value is never read.
- `IllustrationPrompt.SubjectOf`: the `i++` after a two-word match — no second word of a two-word noun is also a single noun, join, colour, kind or topic, so re-processing it changes nothing.
- `IllustrationPrompt.SubjectOf`: the `continue` after a two-word match — the first word of a two-word noun either is not a single noun or maps to the same noun, and `AddNoun` just returned `false`, so falling through adds nothing.
- `IllustrationPrompt.StartsWithVowelSound`: `first.All(char.IsUpper)` into `first.Any(char.IsUpper)` — every first word of the phrase comes from the lists, which are either all-upper (acronyms) or all-lower.
- `IllustrationPrompt.StartsWithVowelSound`: `first != "RAM"` with `"RAM"` replaced by `""` — `R` is not in `"AEFHILMNOSX"`, so the guard against the all-upper `"RAM"` never runs.
- `IllustrationPrompt.Rows`: `StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries` into `&` — the raw-string literals of the lists strip the indent and contain no blank lines or trailing whitespace, so the split produces the same rows either way.
- `GetMyListingsHandler`: `g.First()` into `g.FirstOrDefault()` on `sellerConversations.GroupBy(...).ToDictionary(..., g => g.First().Id)` — `GroupBy` only emits a key for a non-empty group, so the two methods return the same conversation.