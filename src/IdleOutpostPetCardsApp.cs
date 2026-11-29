using System;
using System.Threading;
using System.Windows.Forms;

internal static class IdleOutpostPetCardsApp
{
    private const string Title = "Idle Outpost — карточки питомцев";

    [STAThread]
    private static int Main()
    {
        using (Mutex active = new Mutex(false, @"Local\IdleOutpostFarm.rockbite.zombieoutpost"))
        {
            bool ownsMutex;
            try
            {
                ownsMutex = active.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                ownsMutex = true;
            }
            if (!ownsMutex)
            {
                Show("Игровой сценарий уже запущен.", MessageBoxIcon.Information);
                return 1;
            }

            try
            {
                IdleOutpostWindow.EnablePerMonitorDpi();
                IdleOutpostWindow window = IdleOutpostWindow.AttachToRunningGame();
                int count = new IdleOutpostPetCards().Run(window);
                Show(string.Format("Нажатий зелёной галочки за проход — {0}.", count), MessageBoxIcon.Information);
                return 0;
            }
            catch (OperationCanceledException error)
            {
                Show(error.Message, MessageBoxIcon.Information);
                return 2;
            }
            catch (Exception error)
            {
                Show(error.Message, MessageBoxIcon.Warning);
                return 1;
            }
            finally
            {
                active.ReleaseMutex();
            }
        }
    }

    private static void Show(string message, MessageBoxIcon icon)
    {
        MessageBox.Show(message, Title, MessageBoxButtons.OK, icon);
    }
}
