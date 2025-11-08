using MccDaq;
using System;
using System.ComponentModel;
using System.Reactive.Linq;

namespace Bonsai.MccDaq
{
    /// <summary>
    /// Represents an operator that sets the state of a digital I/O port in a
    /// Measurement Computing device from a sequence of bit values.
    /// </summary>
    [Description("Sets the state of a digital I/O port in a Measurement Computing device from a sequence of port values.")]
    public class DigitalOutput : Sink<short>
    {
        /// <summary>
        /// Gets or sets the board number as defined in the Instacal system config file.
        /// </summary>
        [Description("The board number as defined in the Instacal system config file.")]
        public int BoardNumber { get; set; }

        /// <summary>
        /// Gets or sets the specific digital bit to write on the I/O port.
        /// If no bit is specified, the entire port state is set.
        /// </summary>
        [Description("The specific digital bit to write on the I/O port. If no bit is specified, the entire port state is set.")]
        public int? BitNumber { get; set; }

        /// <summary>
        /// Gets or sets a value specifying the name of the I/O port to write.
        /// </summary>
        [Description("The name of the I/O port to write.")]
        public DigitalPortType PortType { get; set; } = DigitalPortType.AuxPort;

        static void ThrowExceptionForErrorInfo(ErrorInfo error)
        {
            if (error.Value != ErrorInfo.ErrorCode.NoErrors)
            {
                throw new InvalidOperationException(error.Message);
            }
        }

        /// <summary>
        /// Sets the state of a digital I/O port in a Measurement Computing
        /// device from an observable sequence of bit values.
        /// </summary>
        /// <param name="source">
        /// A sequence of 16-bit signed integers where each value represents the either
        /// the state of a single digital output bit, or the state of all digital outputs
        /// in a specified I/O port, depending on the operator configuration.
        /// </param>
        /// <returns>
        /// An observable sequence that is identical to the <paramref name="source"/>
        /// sequence but where there is an additional side effect of setting the
        /// state of a digital I/O port in a Measurement Computing device.
        /// </returns>
        public override IObservable<short> Process(IObservable<short> source)
        {
            return Observable.Defer(() =>
            {
                ErrorInfo configError;
                var portType = PortType;
                var bitNumber = BitNumber;
                var board = new MccBoard(BoardNumber);
                if (bitNumber.HasValue) configError = board.DConfigBit(portType, bitNumber.Value, DigitalPortDirection.DigitalOut);
                else configError = board.DConfigPort(portType, DigitalPortDirection.DigitalOut);
                ThrowExceptionForErrorInfo(configError);

                if (bitNumber.HasValue)
                {
                    return source.Do(input =>
                    {
                        var bitValue = input != 0 ? DigitalLogicState.High : DigitalLogicState.Low;
                        var error = board.DBitOut(portType, bitNumber.Value, bitValue);
                        ThrowExceptionForErrorInfo(error);
                    });
                }
                else return source.Do(dataValue =>
                {
                    var error = board.DOut(portType, dataValue);
                    ThrowExceptionForErrorInfo(error);
                });
            });
        }
    }
}
