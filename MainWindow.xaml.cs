using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using CarSalesAnalytics.Data;
using CarSalesAnalytics.Models;
using CarSalesAnalytics.Services;

namespace CarSalesAnalytics
{
    public partial class MainWindow : Window
    {
        private readonly CarSalesContext _context;
        private readonly DataGeneratorService _dataGenerator;
        private readonly ExcelExportService _excelExport;
        private List<SalesSummary> _allSalesData;
        private int _selectedYear;

        public MainWindow()
        {
            InitializeComponent();
            
            _context = new CarSalesContext();
            _dataGenerator = new DataGeneratorService(_context);
            _excelExport = new ExcelExportService();
            
            InitializeYearComboBox();
            LoadData();
        }

        private void InitializeYearComboBox()
        {
            var currentYear = DateTime.Now.Year;
            for (int year = currentYear - 4; year <= currentYear; year++)
            {
                YearComboBox.Items.Add(year);
            }
            YearComboBox.SelectedItem = currentYear;
            YearComboBox.SelectionChanged += YearComboBox_SelectionChanged;
        }

        private async void LoadData()
        {
            try
            {
                // Создаем базу данных если её нет
                await _context.Database.EnsureCreatedAsync();
                
                // Загружаем данные
                await LoadSalesDataAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при загрузке данных: {ex.Message}", "Ошибка", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadSalesDataAsync()
        {
            try
            {
                var query = from s in _context.Sales
                           join c in _context.Cars on s.CarId equals c.Id
                           group new { s, c } by new { c.Brand, c.Model } into g
                           select new SalesSummary
                           {
                               Brand = g.Key.Brand,
                               Model = g.Key.Model,
                               TotalQuantity = g.Sum(x => x.s.Quantity),
                               TotalSales = g.Sum(x => x.s.SalePrice * x.s.Quantity),
                               AveragePrice = g.Average(x => x.s.SalePrice)
                           };

                _allSalesData = await query.ToListAsync();
                ApplyFilters();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при загрузке данных продаж: {ex.Message}", "Ошибка", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ApplyFilters()
        {
            var filteredData = _allSalesData?.Where(x => 
                x.Brand.Contains(ModelFilterTextBox.Text, StringComparison.OrdinalIgnoreCase) ||
                x.Model.Contains(ModelFilterTextBox.Text, StringComparison.OrdinalIgnoreCase)
            ).ToList() ?? new List<SalesSummary>();

            SalesDataGrid.ItemsSource = filteredData;
            UpdateStatistics(filteredData);
        }

        private void UpdateStatistics(List<SalesSummary> data)
        {
            var totalSales = data.Sum(x => x.TotalSales);
            var totalQuantity = data.Sum(x => x.TotalQuantity);
            var recordCount = data.Count;

            TotalSalesText.Text = $"Общая сумма продаж: {totalSales:N0} руб.";
            TotalQuantityText.Text = $"Общее количество: {totalQuantity:N0} шт.";
            RecordCountText.Text = $"Количество записей: {recordCount}";

            // Выделение строк с суммой больше 25 млн
            foreach (var item in data)
            {
                if (item.TotalSales > 25000000)
                {
                    // Находим строку в DataGrid и выделяем её
                    var row = SalesDataGrid.ItemContainerGenerator.ContainerFromItem(item) as DataGridRow;
                    if (row != null)
                    {
                        row.Background = System.Windows.Media.Brushes.LightYellow;
                    }
                }
            }
        }

        private async void GenerateDataButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                GenerateDataButton.IsEnabled = false;
                GenerateDataButton.Content = "Генерация данных...";
                
                await _dataGenerator.GenerateTestDataAsync();
                await LoadSalesDataAsync();
                
                MessageBox.Show("Тестовые данные успешно сгенерированы!", "Успех", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при генерации данных: {ex.Message}", "Ошибка", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                GenerateDataButton.IsEnabled = true;
                GenerateDataButton.Content = "Сгенерировать тестовые данные";
            }
        }

        private void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var saveFileDialog = new SaveFileDialog
                {
                    Filter = "Excel файлы (*.xlsx)|*.xlsx",
                    FileName = $"Продажи_автомобилей_{_selectedYear}.xlsx"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    var dataToExport = SalesDataGrid.ItemsSource as List<SalesSummary>;
                    if (dataToExport != null)
                    {
                        _excelExport.ExportToExcel(dataToExport, saveFileDialog.FileName);
                        MessageBox.Show("Данные успешно экспортированы в Excel!", "Успех", 
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при экспорте: {ex.Message}", "Ошибка", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void YearComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (YearComboBox.SelectedItem is int year)
            {
                _selectedYear = year;
                // Здесь можно добавить фильтрацию по году, если потребуется
            }
        }

        private void ModelFilterTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilters();
        }

        protected override void OnClosed(EventArgs e)
        {
            _context?.Dispose();
            base.OnClosed(e);
        }
    }
} 