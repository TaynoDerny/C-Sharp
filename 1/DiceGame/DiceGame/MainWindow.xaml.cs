using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DiceGame
{
    public partial class MainWindow : Window
    {
        private static readonly HttpClient Http = CreateHttpClient();

        private readonly int[] _round = new int[3];
        private int _currentPlayer = 1;
        private int _wins1;
        private int _wins2;
        private bool _roundComplete;

        public MainWindow()
        {
            InitializeComponent();
            ResetGame();
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("DiceGame/1.0 (educational app)");
            return client;
        }

        private static async Task<int[]> RollFromApiAsync(int count)
        {
            string url = $"https://www.random.org/integers/?num={count}&min=1&max=6&col=1&base=10&format=plain&rnd=new";
            string text = await Http.GetStringAsync(url);
            int[] values = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                               .Select(int.Parse)
                               .ToArray();

            if (values.Length < count)
            {
                throw new InvalidOperationException("random.org вернул меньше значений, чем требуется.");
            }

            return values.Take(count).ToArray();
        }

        private async void RollButton_Click(object sender, RoutedEventArgs e)
        {
            RollButton.IsEnabled = false;
            try
            {
                if (_roundComplete)
                {
                    ClearBoard();
                }

                if (ModeBox.SelectedIndex == 1)
                {
                    await PlayComputerRoundAsync();
                }
                else
                {
                    await PlayHumanTurnAsync();
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка random.org: " + ex.Message;
            }
            finally
            {
                RollButton.IsEnabled = true;
            }
        }

        private async Task PlayHumanTurnAsync()
        {
            int[] values = await RollFromApiAsync(2);

            if (_currentPlayer == 1)
            {
                await AnimateDiceAsync(Player1Die1, Player1Die2, values[0], values[1]);
                _round[1] = values[0] + values[1];
                _currentPlayer = 2;
                StatusText.Text = $"Игрок 1 выбросил {values[0]} и {values[1]} (сумма {_round[1]}). Ход Игрока 2.";
            }
            else
            {
                await AnimateDiceAsync(Player2Die1, Player2Die2, values[0], values[1]);
                _round[2] = values[0] + values[1];
                FinishRound();
            }
        }

        private async Task PlayComputerRoundAsync()
        {
            int[] values = await RollFromApiAsync(4);

            await AnimateDiceAsync(Player1Die1, Player1Die2, values[0], values[1]);
            _round[1] = values[0] + values[1];

            StatusText.Text = "Компьютер бросает кости...";
            await Task.Delay(500);

            await AnimateDiceAsync(Player2Die1, Player2Die2, values[2], values[3]);
            _round[2] = values[2] + values[3];

            FinishRound();
        }

        private async Task AnimateDiceAsync(DiceControl die1, DiceControl die2, int value1, int value2)
        {
            var random = new Random();

            foreach (DiceControl die in new[] { die1, die2 })
            {
                die.RenderTransformOrigin = new Point(0.5, 0.5);
                var rotate = new RotateTransform();
                die.RenderTransform = rotate;
                rotate.BeginAnimation(RotateTransform.AngleProperty,
                    new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(450))
                    {
                        RepeatBehavior = new RepeatBehavior(2),
                        FillBehavior = FillBehavior.Stop
                    });
            }

            for (int i = 0; i < 12; i++)
            {
                die1.Value = random.Next(1, 7);
                die2.Value = random.Next(1, 7);
                await Task.Delay(80);
            }

            die1.RenderTransform = Transform.Identity;
            die2.RenderTransform = Transform.Identity;
            die1.Value = value1;
            die2.Value = value2;
        }

        private void FinishRound()
        {
            string result;

            if (_round[1] > _round[2])
            {
                _wins1++;
                result = $"Игрок 1 победил ({_round[1]} : {_round[2]}).";
            }
            else if (_round[2] > _round[1])
            {
                _wins2++;
                string winner = ModeBox.SelectedIndex == 1 ? "Компьютер" : "Игрок 2";
                result = $"{winner} победил ({_round[2]} : {_round[1]}).";
            }
            else
            {
                result = $"Ничья ({_round[1]} : {_round[2]}).";
            }

            Player1Score.Text = $"Побед: {_wins1}";
            Player2Score.Text = $"Побед: {_wins2}";
            StatusText.Text = result + " Бросьте ещё.";
            _roundComplete = true;
            _currentPlayer = 1;
        }

        private void ClearBoard()
        {
            _round[1] = 0;
            _round[2] = 0;
            _roundComplete = false;
            _currentPlayer = 1;
            Player1Die1.Value = 1;
            Player1Die2.Value = 1;
            Player2Die1.Value = 1;
            Player2Die2.Value = 1;
            StatusText.Text = "Нажмите «Бросить кости».";
        }

        private void ResetGame()
        {
            _wins1 = 0;
            _wins2 = 0;
            Player1Score.Text = "Побед: 0";
            Player2Score.Text = "Побед: 0";
            ClearBoard();
        }

        private void ModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Player2Name is null)
            {
                return;
            }

            Player2Name.Text = ModeBox.SelectedIndex == 1 ? "Компьютер" : "Игрок 2";
            ResetGame();
        }
    }
}
