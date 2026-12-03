namespace FefoStock.Core;

public sealed class ProductNotFoundException(string barcode)
    : Exception($"No product with barcode '{barcode}'.");

public sealed class InsufficientStockException(int requested, int available)
    : Exception($"Requested {requested} but only {available} unexpired units are available.");
