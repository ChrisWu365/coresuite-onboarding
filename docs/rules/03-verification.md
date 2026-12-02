# Verifiability & Testing Standards

To guarantee zero-defect business logic, all code must satisfy three layers of verification:

## 1. Compile-Time & State Machine Constraints
- **Make Illegal States Unrepresentable**: Use strongly-typed C# `enum` types for all document/workflow statuses. Raw strings are forbidden.
- **Explicit State Machines**: Any entity with lifecycle transitions (approvals, stock movements, ticket workflows) MUST use the `Stateless` library (`StateMachine<TState, TTrigger>`) with explicit guard clauses. Throw domain exceptions on invalid transitions.

## 2. Domain Invariants & Property-Based Testing
- Encapsulate state mutations inside domain entity methods and assert **domain invariants** at the end of every mutation.
- For core calculation engines (tax, discounts, proration, stock allocation, scheduling overlaps), write **Property-Based Tests** using **CsCheck** generating at least 1,000 randomized edge cases (zeros, negatives, tiny decimals, rounding boundaries) to prove invariants hold universally.

## 3. Real Database Integration Tests (Testcontainers)
- Write end-to-end API integration tests using **xUnit** + **Testcontainers.PostgreSql**.
- **EF Core InMemory provider is strictly forbidden** (it masks SQL transaction isolation, row locks, and constraint violations).
- Every critical vertical slice must include: (1) Happy path test, (2) Invalid state transition test, and (3) Unauthorized/Forbidden (403) access test.
