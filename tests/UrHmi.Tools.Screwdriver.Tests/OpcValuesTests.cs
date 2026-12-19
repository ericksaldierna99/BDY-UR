using Opc.Ua;

namespace UrHmi.Tools.Screwdriver.Tests;

public sealed class OpcValuesTests
{
    [Fact]
    public void Structure_fields_flatten_to_overall_result_values()
    {
        var result = FakeOpcStructure.Result(
            FakeOpcStructure.Joining(
                FakeOpcStructure.ResultValue("Final Torque (Nm)", 0, target: 2.4, evaluation: "NOT_OK", physicalQuantity: 2),
                FakeOpcStructure.ResultValue("Final Angle (°)", 1.5, target: 30, evaluation: "OK", physicalQuantity: 3)));

        var pair = SpinBridgeResultDecoder.Decode(latestResult: result);

        Assert.Equal(0, pair.TorqueNm);
        Assert.Equal(1.5, pair.AngleDeg);
    }

    [Fact]
    public void Iformattable_structure_is_not_skipped_as_a_scalar()
    {
        var joining = new FakeOpcStructure(
            ("overallResultValues", new FakeOpcStructure[]
            {
                FakeOpcStructure.ResultValue("Final Torque (Nm)", 2.4),
                FakeOpcStructure.ResultValue("Final Angle (°)", 30)
            }));

        Assert.True(joining is IFormattable);
        var pair = SpinBridgeResultDecoder.Decode(latestResult: joining);
        Assert.Equal(2.4, pair.TorqueNm);
        Assert.Equal(30, pair.AngleDeg);
    }

    [Fact]
    public void Array_of_extension_objects_unwraps_result_content()
    {
        var joining = FakeOpcStructure.Joining(
            FakeOpcStructure.ResultValue("Final Torque (Nm)", 1.25),
            FakeOpcStructure.ResultValue("Final Angle (°)", 45),
            FakeOpcStructure.ResultValue("Final Insertion Depth (mm)", 4.2, physicalQuantity: 6));
        var envelope = new FakeOpcStructure(("ResultContent", new FakeOpcStructure[] { joining }));

        var unwrapped = OpcValues.Unwrap(envelope);
        var pair = SpinBridgeResultDecoder.Decode(latestResult: unwrapped);

        Assert.Equal(1.25, pair.TorqueNm);
        Assert.Equal(45, pair.AngleDeg);
        Assert.Equal(4.2, pair.DepthMm);
    }

    [Fact]
    public void Notification_value_property_unwraps_to_joining_result()
    {
        var joining = FakeOpcStructure.ResultDataType(
            FakeOpcStructure.Joining(
                FakeOpcStructure.ResultValue("final torque", 2.0039),
                FakeOpcStructure.ResultValue("final angle", 1410.10),
                FakeOpcStructure.ResultValue("final insertion depth", 12.422)));
#pragma warning disable CS0618
        var notification = new FakeDataChange(new DataValue(new Variant(joining)));
#pragma warning restore CS0618

        var unwrapped = OpcValues.Unwrap(notification);
        var pair = SpinBridgeResultDecoder.Decode(latestResult: unwrapped);

        Assert.Equal(2.0039, pair.TorqueNm);
        Assert.Equal(1410.10, pair.AngleDeg);
        Assert.Equal(12.422, pair.DepthMm);
    }

    private sealed class FakeDataChange(DataValue value) : IEncodeable
    {
        public DataValue Value { get; } = value;

        public ExpandedNodeId TypeId => ExpandedNodeId.Null;

        public ExpandedNodeId BinaryEncodingId => ExpandedNodeId.Null;

        public ExpandedNodeId XmlEncodingId => ExpandedNodeId.Null;

        public void Encode(IEncoder encoder)
        {
        }

        public void Decode(IDecoder decoder)
        {
        }

        public bool IsEqual(IEncodeable? encodeable) => ReferenceEquals(this, encodeable);

        public object Clone() => this;
    }
}
