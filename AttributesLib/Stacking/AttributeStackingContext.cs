namespace AttributesLib.Stacking
{
    public readonly record struct AttributeStackingContext<T>(T DestinationValue, T SourceValue, int DestinationQuantity, int MovedQuantity);
}
