using System;
using System.Linq;
using System.Threading.Tasks;
using ViacQuickenConverter.Viac.CurrencyConversion;
using ViacQuickenConverter.Viac.Error;
using ViacQuickenConverter.Viac.Text;

namespace ViacQuickenConverter.Viac
{
    public partial class ExchangeSettlementParser
    {
        private readonly ExchangeRateClient _exchangeRateClient;

        public ExchangeSettlementParser(ExchangeRateClient exchangeRateClient)
        {
            _exchangeRateClient = exchangeRateClient;
        }

        public async Task<Order> ParseAsync(string text, string filePath)
        {
            var orderFields = ExtractOrderDetails(text, filePath);
            var units = orderFields.Amount / orderFields.Price;
            var (fee, feeRemark) = await ConvertStampDutyAsync(orderFields);
            if (orderFields.Currency == "USD")
            {
                return new Order(orderFields.PortfolioNumber,
                                 orderFields.SecurityName,
                                 orderFields.Isin,
                                 orderFields.Type,
                                 units,
                                 orderFields.Price,
                                 orderFields.Amount,
                                 orderFields.Date,
                                 "Already in USD, no currency conversion necessary" + feeRemark,
                                 fee);
            }

            var exchangeRate = await _exchangeRateClient.GetExchangeRateAsync(orderFields.Currency, "USD", orderFields.Date);
            var usdPrice = orderFields.Price * exchangeRate;
            var usdAmount = orderFields.Amount * exchangeRate;
            var remark = $"{orderFields.Currency}-USD ({exchangeRate:F6}), Price: {orderFields.Price:F2}, Amt: {orderFields.Amount:F2}{feeRemark}";

            return new Order(orderFields.PortfolioNumber,
                             orderFields.SecurityName,
                             orderFields.Isin,
                             orderFields.Type,
                             units,
                             usdPrice,
                             usdAmount,
                             orderFields.Date,
                             remark,
                             fee);
        }

        // VIAC prints the stamp duty on foreign securities with the sign of its effect on the cash: positive on a buy,
        // negative on a sell. Quicken expects the commission as a positive USD amount on both.
        private async Task<(decimal? Fee, string Remark)> ConvertStampDutyAsync(OrderFields orderFields)
        {
            if (orderFields.StampDuty is not { } stampDuty)
            {
                return (null, string.Empty);
            }

            var stampDutyAmount = Math.Abs(stampDuty.Amount);
            if (stampDuty.Currency == "USD")
            {
                return (stampDutyAmount, $", Stamp duty: USD {stampDutyAmount:F2}");
            }

            var exchangeRate = await _exchangeRateClient.GetExchangeRateAsync(stampDuty.Currency, "USD", orderFields.Date);
            return (stampDutyAmount * exchangeRate, $", Stamp duty: {stampDuty.Currency} {stampDutyAmount:F2} at {stampDuty.Currency}-USD ({exchangeRate:F6})");
        }

        private static OrderFields ExtractOrderDetails(string text, string filePath)
        {
            string? portfolioNumber = null;
            var orderType = OrderType.Unknown;
            string? securityName = null;
            string? isin = null;
            decimal price = 0;
            string? currency = null;
            decimal amount = 0;
            DateTime orderDate = default;
            (decimal Amount, string Currency)? stampDuty = null;
            foreach (var line in text.Split(Environment.NewLine))
            {
                if (line.StartsWith("Portfolio"))
                {
                    portfolioNumber = GetPortfolioNumber(line);
                }
                else if (line.StartsWith("Order:"))
                {
                    orderType = GetOrderType(line);
                }
                else if (line.StartsWith("Stamp duty"))
                {
                    stampDuty = GetStampDutyAndCurrency(line);
                }
                else if (line.Contains("units") || line.Contains("Qty"))
                {
                    securityName = GetSecurityName(line);
                }
                else if (line.Contains("ISIN:"))
                {
                    isin = GetIsin(line);
                }
                else if (line.Contains("Price:"))
                {
                    (price, currency) = GetPriceAndCurrency(line);
                }
                else if (line.Contains("Amount"))
                {
                    amount = GetAmount(line);
                }
                else if (line.Contains("Charged amount:"))
                {
                    orderDate = GetOrderDate(line);
                }
            }

            if (portfolioNumber == null)
            {
                throw new ValueNotFoundException(ErrorFieldNames.PortfolioNumber, filePath);
            }

            if (orderType == OrderType.Unknown)
            {
                throw new ValueNotFoundException(ErrorFieldNames.OrderType, filePath);
            }

            if (securityName is null)
            {
                throw new ValueNotFoundException(ErrorFieldNames.SecurityName, filePath);
            }

            if (isin is null)
            {
                throw new ValueNotFoundException(ErrorFieldNames.Isin, filePath);
            }

            if (price == 0)
            {
                throw new ValueNotFoundException(ErrorFieldNames.Price, filePath);
            }

            if (currency is null)
            {
                throw new ValueNotFoundException(ErrorFieldNames.Currency, filePath);
            }

            if (amount == 0)
            {
                throw new ValueNotFoundException(ErrorFieldNames.Amount, filePath);
            }

            if (orderDate == default)
            {
                throw new ValueNotFoundException(ErrorFieldNames.OrderDate, filePath);
            }

            return new OrderFields(portfolioNumber,
                                   securityName,
                                   isin,
                                   orderType,
                                   price,
                                   amount,
                                   currency,
                                   orderDate,
                                   stampDuty);
        }

        private static string GetPortfolioNumber(string line)
        {
            var lineComponents = LineParser.SplitLine(line, 2, LineParser.WordCountRequirement.Exact, ErrorFieldNames.PortfolioNumber);
            return lineComponents[^1];
        }

        private static OrderType GetOrderType(string line)
        {
            var lineComponents = LineParser.SplitLine(line, 2, LineParser.WordCountRequirement.Exact, ErrorFieldNames.OrderType);
            var orderTypeString = lineComponents[^1];

            return Enum.TryParse(orderTypeString, out OrderType orderType) ? orderType :
                       throw new ValueInvalidException(ErrorFieldNames.OrderType, line, lineComponents.Length, orderTypeString);
        }

        private static string GetSecurityName(string line)
        {
            var lineComponents = LineParser.SplitLine(line, 3, LineParser.WordCountRequirement.Minimum, ErrorFieldNames.SecurityName);
            var name = string.Join(" ", lineComponents.Skip(2));
            if (name.Length == 0)
            {
                throw new ValueNotFoundException(ErrorFieldNames.SecurityName, line);
            }

            name = name.Replace("(old)", string.Empty);
            name = MultipleWhitespaceRegex().Replace(name, " ");

            return name.Trim();
        }

        private static string GetIsin(string line)
        {
            var lineComponents = LineParser.SplitLine(line, 2, LineParser.WordCountRequirement.Exact, ErrorFieldNames.Isin);
            return lineComponents[^1];
        }

        private static (decimal Price, string Currency) GetPriceAndCurrency(string line)
        {
            var lineComponents = LineParser.SplitLine(line, 3, LineParser.WordCountRequirement.Exact, ErrorFieldNames.PriceAndCurrency);
            var priceString = lineComponents[^1].Replace("'", "");
            var currency = lineComponents[^2];

            return decimal.TryParse(priceString, out var price) ? (price, currency) :
                       throw new ValueInvalidException(ErrorFieldNames.Price, line, lineComponents.Length, priceString);
        }

        private static (decimal Amount, string Currency) GetStampDutyAndCurrency(string line)
        {
            var lineComponents = LineParser.SplitLine(line, 4, LineParser.WordCountRequirement.Exact, ErrorFieldNames.StampDutyAndCurrency);
            var stampDutyString = lineComponents[^1].Replace("'", "");
            var currency = lineComponents[^2];

            return decimal.TryParse(stampDutyString, out var stampDuty) ? (stampDuty, currency) :
                       throw new ValueInvalidException(ErrorFieldNames.StampDuty, line, lineComponents.Length, stampDutyString);
        }

        private static decimal GetAmount(string line)
        {
            var lineComponents = LineParser.SplitLine(line, 3, LineParser.WordCountRequirement.Exact, ErrorFieldNames.Amount);
            var amountString = lineComponents[^1].Replace("'", "");

            return decimal.TryParse(amountString, out var amount) ? amount : throw new ValueInvalidException(ErrorFieldNames.Amount, line, lineComponents.Length, amountString);
        }

        private static DateTime GetOrderDate(string line)
        {
            var lineComponents = LineParser.SplitLine(line, 7, LineParser.WordCountRequirement.Exact, ErrorFieldNames.OrderDate);
            const int expectedWordNumber = 5;
            var orderDateString = lineComponents[expectedWordNumber - 1];

            return DateParser.TryParse(orderDateString, out var orderDate) ? orderDate :
                       throw new ValueInvalidException(ErrorFieldNames.OrderDate, line, expectedWordNumber, orderDateString);
        }

        [System.Text.RegularExpressions.GeneratedRegex(@"\s+")]
        private static partial System.Text.RegularExpressions.Regex MultipleWhitespaceRegex();

        private readonly record struct OrderFields(
            string PortfolioNumber,
            string SecurityName,
            string Isin,
            OrderType Type,
            decimal Price,
            decimal Amount,
            string Currency,
            DateTime Date,
            (decimal Amount, string Currency)? StampDuty);
    }

    /// <summary>
    ///     Represents a security purchase or sale order from a VIAC statement.
    /// </summary>
    /// <param name="PortfolioNumber">The portfolio number associated with the order.</param>
    /// <param name="SecurityName">The name of the security that was bought or sold.</param>
    /// <param name="Isin">The ISIN of the security that was bought or sold.</param>
    /// <param name="Type">The type of order (buy or sell).</param>
    /// <param name="Units">Units (amount ÷ price).</param>
    /// <param name="Price">Price per unit.</param>
    /// <param name="Amount">Total order amount (price × units).</param>
    /// <param name="Date">The date the order was executed.</param>
    /// <param name="Remark">Notes about the currency conversion and the stamp duty.</param>
    /// <param name="Fee">The stamp duty in USD as a positive number, or null when the statement shows none.</param>
    public readonly record struct Order(
        string PortfolioNumber,
        string SecurityName,
        string Isin,
        OrderType Type,
        decimal Units,
        decimal Price,
        decimal Amount,
        DateTime Date,
        string Remark = "Already in USD, no currency conversion necessary",
        decimal? Fee = null);

    public enum OrderType
    {
        Unknown,

        Buy,

        Sell,
    }
}