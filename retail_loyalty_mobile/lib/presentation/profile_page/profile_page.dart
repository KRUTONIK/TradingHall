import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:retail_loyalty_mobile/components/utils/app_formatters.dart';
import 'package:retail_loyalty_mobile/domain/models/customer.dart';
import 'package:retail_loyalty_mobile/domain/models/history_item.dart';
import 'package:retail_loyalty_mobile/presentation/common/empty_view.dart';
import 'package:retail_loyalty_mobile/presentation/common/error_panel.dart';
import 'package:retail_loyalty_mobile/presentation/profile_bloc/profile_bloc.dart';
import 'package:retail_loyalty_mobile/presentation/profile_bloc/profile_event.dart';
import 'package:retail_loyalty_mobile/presentation/profile_bloc/profile_state.dart';

class ProfilePage extends StatelessWidget {
  const ProfilePage({super.key});

  @override
  Widget build(BuildContext context) {
    return BlocBuilder<ProfileBloc, ProfileState>(
      builder: (context, state) {
        if (state.isLoading && state.data == null) {
          return const Center(child: CircularProgressIndicator());
        }

        if (state.error != null && state.data == null) {
          return ListView(
            physics: const AlwaysScrollableScrollPhysics(),
            children: [
              const SizedBox(height: 16),
              ErrorPanel(
                message: state.error!,
                onRetry: () => context.read<ProfileBloc>().add(const ProfileLoadRequested()),
              ),
            ],
          );
        }

        final data = state.data;
        if (data == null) {
          return const EmptyView(
            icon: Icons.account_circle_outlined,
            title: 'Профиль пока не загружен',
          );
        }

        return RefreshIndicator(
          onRefresh: () async => context.read<ProfileBloc>().add(const ProfileLoadRequested()),
          child: ListView(
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.symmetric(vertical: 12),
            children: [
              _CustomerCard(customer: data.customer),
              Padding(
                padding: const EdgeInsets.fromLTRB(20, 20, 20, 8),
                child: Row(
                  children: [
                    Text('История бонусов', style: Theme.of(context).textTheme.titleLarge),
                    const Spacer(),
                    if (state.isLoading) const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2)),
                  ],
                ),
              ),
              if (data.history.isEmpty)
                const Padding(
                  padding: EdgeInsets.only(top: 36),
                  child: EmptyView(
                    icon: Icons.history,
                    title: 'Операций пока нет',
                    subtitle: 'Начисления и списания появятся после покупок.',
                  ),
                )
              else
                ...data.history.map((item) => _HistoryCard(item: item)),
              const SizedBox(height: 20),
            ],
          ),
        );
      },
    );
  }
}

class _CustomerCard extends StatelessWidget {
  final Customer customer;

  const _CustomerCard({required this.customer});

  @override
  Widget build(BuildContext context) {
    return Card(
      clipBehavior: Clip.antiAlias,
      child: Container(
        decoration: BoxDecoration(
          gradient: LinearGradient(
            begin: Alignment.topLeft,
            end: Alignment.bottomRight,
            colors: [
              Theme.of(context).colorScheme.primary,
              Theme.of(context).colorScheme.secondary,
            ],
          ),
        ),
        child: Padding(
          padding: const EdgeInsets.all(20),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  const Icon(Icons.loyalty, color: Colors.white, size: 34),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Text(
                      'Карта участника',
                      style: Theme.of(context).textTheme.titleLarge?.copyWith(color: Colors.white),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 24),
              Text(
                customer.name,
                style: Theme.of(context).textTheme.headlineSmall?.copyWith(color: Colors.white),
              ),
              const SizedBox(height: 4),
              Text(customer.phone, style: const TextStyle(color: Colors.white70, fontSize: 16)),
              const SizedBox(height: 24),
              const Text('Бонусный баланс', style: TextStyle(color: Colors.white70)),
              const SizedBox(height: 4),
              Text(
                '${AppFormatters.bonus(customer.bonusBalance)} бонусов',
                style: Theme.of(context).textTheme.headlineMedium?.copyWith(color: Colors.white),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _HistoryCard extends StatelessWidget {
  final BonusHistoryItem item;

  const _HistoryCard({required this.item});

  @override
  Widget build(BuildContext context) {
    final color = item.isPositive ? Colors.green.shade700 : Colors.red.shade700;
    final background = item.isPositive ? Colors.green.shade50 : Colors.red.shade50;

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            CircleAvatar(
              backgroundColor: background,
              child: Icon(item.isPositive ? Icons.add : Icons.remove, color: color),
            ),
            const SizedBox(width: 14),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Expanded(
                        child: Text(
                          _operationTitle(item.operationType),
                          style: Theme.of(context).textTheme.titleMedium,
                        ),
                      ),
                      Text(
                        AppFormatters.signedBonus(item.amount),
                        style: Theme.of(context).textTheme.titleMedium?.copyWith(color: color),
                      ),
                    ],
                  ),
                  const SizedBox(height: 4),
                  Text(item.description.isEmpty ? 'Операция по бонусному счёту' : item.description),
                  const SizedBox(height: 8),
                  Wrap(
                    spacing: 12,
                    runSpacing: 6,
                    children: [
                      _MetaText(icon: Icons.schedule, text: AppFormatters.dateTime(item.createdAt)),
                      _MetaText(icon: Icons.account_balance_wallet_outlined, text: 'Баланс: ${AppFormatters.bonus(item.balanceAfter)}'),
                      if (item.purchaseId != null) _MetaText(icon: Icons.receipt_long_outlined, text: 'Чек №${item.purchaseId}'),
                    ],
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  String _operationTitle(String type) {
    switch (type) {
      case 'Accrual':
        return 'Начисление';
      case 'Redeem':
        return 'Списание';
      case 'RedeemRollback':
        return 'Возврат списанных бонусов';
      case 'AccrualRollback':
        return 'Отмена начисления';
      case 'ManualAccrual':
        return 'Ручное начисление';
      case 'ManualRedeem':
        return 'Ручное списание';
      default:
        return type;
    }
  }
}

class _MetaText extends StatelessWidget {
  final IconData icon;
  final String text;

  const _MetaText({required this.icon, required this.text});

  @override
  Widget build(BuildContext context) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Icon(icon, size: 16, color: Theme.of(context).colorScheme.outline),
        const SizedBox(width: 4),
        Text(text, style: Theme.of(context).textTheme.bodyMedium),
      ],
    );
  }
}
