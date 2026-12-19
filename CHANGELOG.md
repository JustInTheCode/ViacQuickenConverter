# Changelog

All notable changes to this project will be documented in this file.

## [1.1.4] - 2026-12-19

### Fixes

- The stamp duty on foreign securities (for example the iShares ETFs) is written to `commissionFee` in USD, and `amount` includes it on buys and deducts it on sells. Before, it was missing.
- A reimbursement of an excess contribution is no longer booked as a cash outflow; its amount is 0, because the excess is never credited to the 3a account.
- Exchange rates are read from `api.frankfurter.dev/v1` directly instead of through the redirect of `api.frankfurter.app`.

## [1.1.3] - 2026-12-18

### Fixes

- Error messages for merger statements name the right field. A missing old ISIN was reported as the new one and the reverse, a missing new security name as the old one, and an unreadable new ratio as the old ratio.

## [1.1.2] - 2026-12-17

### Fixes

- Dates are read in VIAC's day.month.year format on every machine. With US regional settings, a date such as `04.12.2026` was read as 12 April instead of 4 December, without an error.
- The converter no longer depends on the regional settings of the machine. With French-Swiss settings, amounts could not be read and the conversion stopped with an error.

### Changes

- The ZIP files are published as GitHub releases and no longer kept in the `download` folder of the repository.
- The README states that statements must be in English.

## [1.1.1] - 2026-11-18

### Fixes

- Dividend statements using the newer "distribution" wording ("Type of distribution:", "Distribution:") are now parsed instead of failing.
- Withholding tax refunds labelled "Refund Swiss withholding tax" are recognised as tax refunds.

## [1.1.0] - 2026-01-13

### Features

- Processing of reimbursements (refunds when contributions exceed the allowed maximum for 3a accounts).

## [1.0.0] - 2025-12-18

Initial release.

### Features

- Converts VIAC 3a retirement account PDF statements to Quicken-compatible CSV format.
- Processes multiple statement types:
    - **Exchange Settlements**: Buy/sell transactions from fund exchanges.
    - **Dividend Payments**: Income from securities, with automatic currency conversion when needed.
    - **Dividend Cancellations**: Handles cancelled dividend payments.
    - **Deposits**: Contributions to the 3a retirement account.
    - **Interest Payments**: Interest credited to the account.
    - **Commissions**: Fee transactions.
    - **Mergers**: Fund fusions with ISIN updates across all historical transactions.
- Automatically fetches **historical exchange rates** from Frankfurter API for accurate currency conversions.
- Maintains **newest ISIN** across all transactions to prevent duplicate securities in Quicken.
- Maintains **newest security names** to handle rebranding (e.g., Credit Suisse CSIF → UBS funds).
- Special **merger handling** that preserves tax lots by updating ISINs throughout transaction history.
- Validates currency codes against supported currencies before attempting conversions.
- Provides detailed **parsing summary** showing count of each transaction type processed.
- Prevents overwriting previous output files by **auto-incrementing file names**.
- Requires **user confirmation** when mergers are detected, with guidance on proper import workflow.
- Comprehensive **error handling** with context-aware error messages indicating which field failed and why.
