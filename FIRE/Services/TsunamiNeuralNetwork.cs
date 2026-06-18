using System;

namespace FIRE.Services
{
    /// <summary>
    /// Jaringan Saraf Tiruan (Artificial Neural Network) sederhana yang dibangun
    /// dari nol untuk memprediksi tingkat risiko tsunami.
    ///
    /// Arsitektur : 4 input -> N hidden neuron (sigmoid) -> 1 output (sigmoid)
    /// Input      : magnitudo gempa, kedalaman gempa, jarak episentrum ke pantai,
    ///              perubahan tinggi muka air laut (semua dinormalisasi 0..1)
    /// Output     : probabilitas risiko tsunami 0..1
    ///
    /// Proses pembelajaran memakai algoritma BACKPROPAGATION (gradient descent)
    /// dengan loss MSE, dilatih pada dataset sintetis yang dibangkitkan dari
    /// pengetahuan domain (gempa besar + dangkal + dekat pantai => risiko tinggi).
    /// </summary>
    public class TsunamiNeuralNetwork
    {
        private readonly int _inputCount = 4;
        private readonly int _hiddenCount;
        private readonly Random _rng;

        // Bobot & bias
        private double[,] _w1; // input  -> hidden  [hidden, input]
        private double[] _b1;  // bias hidden
        private double[] _w2;  // hidden -> output  [hidden]
        private double _b2;    // bias output

        public bool IsTrained { get; private set; }
        public double LastTrainingError { get; private set; }

        public TsunamiNeuralNetwork(int hiddenCount = 6, int seed = 42)
        {
            _hiddenCount = hiddenCount;
            _rng = new Random(seed);

            _w1 = new double[_hiddenCount, _inputCount];
            _b1 = new double[_hiddenCount];
            _w2 = new double[_hiddenCount];

            // Inisialisasi bobot acak kecil (-0.5 .. 0.5)
            for (int h = 0; h < _hiddenCount; h++)
            {
                for (int i = 0; i < _inputCount; i++)
                    _w1[h, i] = _rng.NextDouble() - 0.5;
                _b1[h] = _rng.NextDouble() - 0.5;
                _w2[h] = _rng.NextDouble() - 0.5;
            }
            _b2 = _rng.NextDouble() - 0.5;
        }

        // ---------- Fungsi aktivasi ----------
        private static double Sigmoid(double x) => 1.0 / (1.0 + Math.Exp(-x));
        private static double SigmoidDerivative(double activated) => activated * (1.0 - activated);

        // ---------- FEEDFORWARD ----------
        // Mengembalikan output sekaligus mengisi aktivasi hidden (untuk backprop).
        private double Feedforward(double[] x, double[] hiddenOut)
        {
            for (int h = 0; h < _hiddenCount; h++)
            {
                double sum = _b1[h];
                for (int i = 0; i < _inputCount; i++)
                    sum += _w1[h, i] * x[i];
                hiddenOut[h] = Sigmoid(sum);
            }

            double outSum = _b2;
            for (int h = 0; h < _hiddenCount; h++)
                outSum += _w2[h] * hiddenOut[h];

            return Sigmoid(outSum);
        }

        /// <summary>Prediksi risiko (0..1) dari vektor input ternormalisasi.</summary>
        public double Predict(double[] input)
        {
            var hidden = new double[_hiddenCount];
            return Feedforward(input, hidden);
        }

        // ---------- BACKPROPAGATION ----------
        /// <summary>
        /// Melatih jaringan dengan backpropagation pada pasangan (input, target).
        /// </summary>
        public void Train(double[][] inputs, double[] targets, int epochs = 4000, double learningRate = 0.5)
        {
            var hidden = new double[_hiddenCount];

            for (int epoch = 0; epoch < epochs; epoch++)
            {
                double epochError = 0;

                for (int s = 0; s < inputs.Length; s++)
                {
                    double[] x = inputs[s];
                    double target = targets[s];

                    // 1) Forward pass
                    double output = Feedforward(x, hidden);

                    // 2) Hitung error output
                    double error = output - target;
                    epochError += error * error;

                    // 3) Gradien layer output (delta = error * f'(out))
                    double deltaOut = error * SigmoidDerivative(output);

                    // 4) Gradien layer hidden
                    var deltaHidden = new double[_hiddenCount];
                    for (int h = 0; h < _hiddenCount; h++)
                        deltaHidden[h] = deltaOut * _w2[h] * SigmoidDerivative(hidden[h]);

                    // 5) Update bobot hidden -> output
                    for (int h = 0; h < _hiddenCount; h++)
                        _w2[h] -= learningRate * deltaOut * hidden[h];
                    _b2 -= learningRate * deltaOut;

                    // 6) Update bobot input -> hidden
                    for (int h = 0; h < _hiddenCount; h++)
                    {
                        for (int i = 0; i < _inputCount; i++)
                            _w1[h, i] -= learningRate * deltaHidden[h] * x[i];
                        _b1[h] -= learningRate * deltaHidden[h];
                    }
                }

                LastTrainingError = epochError / inputs.Length;
            }

            IsTrained = true;
        }

        /// <summary>
        /// Membangkitkan dataset sintetis berlabel dari pengetahuan domain tsunami
        /// lalu melatih jaringan. Dipanggil sekali saat aplikasi mulai.
        /// </summary>
        public void TrainOnSyntheticData(int samples = 600)
        {
            var inputs = new double[samples][];
            var targets = new double[samples];

            for (int s = 0; s < samples; s++)
            {
                // Nilai mentah acak dalam rentang realistis
                double mag = 4.5 + _rng.NextDouble() * 5.0;     // 4.5 - 9.5 SR
                double depth = _rng.NextDouble() * 700.0;       // 0 - 700 km
                double dist = _rng.NextDouble() * 500.0;        // 0 - 500 km ke pantai
                double sea = _rng.NextDouble() * 6.0;           // 0 - 6 m kenaikan muka air

                double[] norm = Normalize(mag, depth, dist, sea);

                // Label heuristik (pengetahuan pakar) -> "kebenaran" untuk dilatih
                double score = 0;
                score += Math.Clamp((mag - 6.5) / 3.0, 0, 1) * 0.45;     // magnitudo dominan
                score += Math.Clamp((70.0 - depth) / 70.0, 0, 1) * 0.25; // makin dangkal makin bahaya
                score += Math.Clamp((200.0 - dist) / 200.0, 0, 1) * 0.15;// makin dekat makin bahaya
                score += Math.Clamp(sea / 3.0, 0, 1) * 0.15;             // kenaikan muka air

                // sedikit noise + threshold halus
                score = Math.Clamp(score + (_rng.NextDouble() - 0.5) * 0.05, 0, 1);

                inputs[s] = norm;
                targets[s] = score;
            }

            Train(inputs, targets, epochs: 3000, learningRate: 0.4);
        }

        /// <summary>Normalisasi nilai mentah sensor ke rentang 0..1 untuk masuk jaringan.</summary>
        public static double[] Normalize(double magnitude, double depthKm, double distanceKm, double seaLevelM)
        {
            return new double[]
            {
                Math.Clamp((magnitude - 4.5) / 5.0, 0, 1),   // 4.5..9.5 SR
                Math.Clamp(1.0 - depthKm / 700.0, 0, 1),     // dangkal => mendekati 1
                Math.Clamp(1.0 - distanceKm / 500.0, 0, 1),  // dekat   => mendekati 1
                Math.Clamp(seaLevelM / 6.0, 0, 1),           // 0..6 m
            };
        }
    }
}
