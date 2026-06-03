using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace VeloFetch.UI.ViewModels
{
    public sealed class DeveloperProfile
    {
        public string Name { get; init; } = string.Empty;
        public string Role { get; init; } = string.Empty;
        public string Contribution { get; init; } = string.Empty;
        public string GitHubUrl { get; init; } = string.Empty;
        public string LinkedInUrl { get; init; } = string.Empty;
        public string? PortfolioUrl { get; init; }
        public string ImagePath { get; init; } = string.Empty;
        public string Initials { get; init; } = string.Empty;
    }

    public sealed class DevelopersViewModel : ViewModelBase
    {
        public ObservableCollection<DeveloperProfile> Developers { get; } = new()
        {
            new DeveloperProfile
            {
                Name = "Luai Anwar Alarify",
                Role = "Backend .NET Developer",
                Contribution = "Backend .NET development, application services, and reliable server-side workflows for VeloFetch.",
                GitHubUrl = "https://github.com/LoayCpp",
                LinkedInUrl = "https://www.linkedin.com/in/luai-anwar/",
                ImagePath = "pack://application:,,,/Assets/Developers/luai-anwar-alarify.png",
                Initials = "LA"
            },
            new DeveloperProfile
            {
                Name = "Mahmoud Ahmed",
                Role = "Backend .NET Developer",
                Contribution = "Backend .NET development, data persistence, download workflows, and release engineering for VeloFetch.",
                GitHubUrl = "https://github.com/mahmoud-refaay",
                LinkedInUrl = "https://www.linkedin.com/in/mahmoud-ahmed-refaay/",
                PortfolioUrl = "https://mahmoud-refay.site/",
                ImagePath = "pack://application:,,,/Assets/Developers/mahmoud ahmed.jpeg",
                Initials = "MA"
            }
        };

        public ICommand OpenGitHubCommand { get; }
        public ICommand OpenLinkedInCommand { get; }
        public ICommand OpenPortfolioCommand { get; }

        public DevelopersViewModel()
        {
            OpenGitHubCommand = new RelayCommand<DeveloperProfile>(profile => OpenUrl(profile?.GitHubUrl));
            OpenLinkedInCommand = new RelayCommand<DeveloperProfile>(profile => OpenUrl(profile?.LinkedInUrl));
            OpenPortfolioCommand = new RelayCommand<DeveloperProfile>(profile => OpenUrl(profile?.PortfolioUrl));
        }

        private static void OpenUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
    }
}
