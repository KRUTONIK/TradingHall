import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:retail_loyalty_mobile/components/utils/app_formatters.dart';
import 'package:retail_loyalty_mobile/domain/models/offer.dart';
import 'package:retail_loyalty_mobile/presentation/common/empty_view.dart';
import 'package:retail_loyalty_mobile/presentation/common/error_panel.dart';
import 'package:retail_loyalty_mobile/presentation/offers_bloc/offers_bloc.dart';
import 'package:retail_loyalty_mobile/presentation/offers_bloc/offers_event.dart';
import 'package:retail_loyalty_mobile/presentation/offers_bloc/offers_state.dart';

class OffersPage extends StatelessWidget {
  const OffersPage({super.key});

  @override
  Widget build(BuildContext context) {
    return BlocBuilder<OffersBloc, OffersState>(
      builder: (context, state) {
        if (state.isLoading && state.offers.isEmpty) {
          return const Center(child: CircularProgressIndicator());
        }

        if (state.error != null && state.offers.isEmpty) {
          return ListView(
            physics: const AlwaysScrollableScrollPhysics(),
            children: [
              const SizedBox(height: 16),
              ErrorPanel(
                message: state.error!,
                onRetry: () => context.read<OffersBloc>().add(const OffersLoadRequested()),
              ),
            ],
          );
        }

        return RefreshIndicator(
          onRefresh: () async => context.read<OffersBloc>().add(const OffersLoadRequested()),
          child: state.offers.isEmpty
              ? ListView(
                  physics: const AlwaysScrollableScrollPhysics(),
                  children: const [
                    SizedBox(height: 120),
                    EmptyView(
                      icon: Icons.local_offer_outlined,
                      title: 'Активных предложений нет',
                      subtitle: 'Когда появятся персональные акции или купоны, они будут здесь.',
                    ),
                  ],
                )
              : ListView(
                  physics: const AlwaysScrollableScrollPhysics(),
                  padding: const EdgeInsets.symmetric(vertical: 12),
                  children: [
                    if (state.isLoading)
                      const Padding(
                        padding: EdgeInsets.only(top: 4, bottom: 8),
                        child: Center(child: SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2))),
                      ),
                    ...state.offers.map((offer) => _OfferCard(offer: offer)),
                    const SizedBox(height: 20),
                  ],
                ),
        );
      },
    );
  }
}

class _OfferCard extends StatelessWidget {
  final Offer offer;

  const _OfferCard({required this.offer});

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                CircleAvatar(
                  backgroundColor: Theme.of(context).colorScheme.primaryContainer,
                  child: Icon(
                    offer.isCoupon ? Icons.confirmation_number_outlined : Icons.local_offer_outlined,
                    color: Theme.of(context).colorScheme.primary,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(offer.name, style: Theme.of(context).textTheme.titleLarge),
                      const SizedBox(height: 4),
                      Text(_offerKind(offer), style: Theme.of(context).textTheme.bodyMedium),
                    ],
                  ),
                ),
              ],
            ),
            if (offer.description != null && offer.description!.trim().isNotEmpty) ...[
              const SizedBox(height: 14),
              Text(offer.description!),
            ],
            const SizedBox(height: 14),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                _Badge(icon: Icons.percent, text: _discountText(offer)),
                _Badge(icon: Icons.add_card, text: _bonusText(offer)),
                _Badge(icon: Icons.shopping_basket_outlined, text: _applicabilityText(offer)),
                if (offer.minReceiptAmount > 0)
                  _Badge(icon: Icons.payments_outlined, text: 'От ${AppFormatters.money(offer.minReceiptAmount)}'),
              ],
            ),
            if (offer.code != null && offer.code!.trim().isNotEmpty) ...[
              const SizedBox(height: 16),
              Container(
                width: double.infinity,
                padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
                decoration: BoxDecoration(
                  color: Theme.of(context).colorScheme.secondaryContainer,
                  borderRadius: BorderRadius.circular(16),
                  border: Border.all(color: Theme.of(context).colorScheme.secondary.withOpacity(0.25)),
                ),
                child: Row(
                  children: [
                    const Icon(Icons.qr_code_2),
                    const SizedBox(width: 10),
                    const Text('Код купона: '),
                    Expanded(
                      child: Text(
                        offer.code!,
                        style: Theme.of(context).textTheme.titleMedium,
                        textAlign: TextAlign.end,
                      ),
                    ),
                  ],
                ),
              ),
            ],
            const SizedBox(height: 14),
            Row(
              children: [
                Icon(Icons.event_available_outlined, size: 18, color: Theme.of(context).colorScheme.outline),
                const SizedBox(width: 6),
                Expanded(
                  child: Text(
                    'Действует с ${AppFormatters.date(offer.startDate)} по ${AppFormatters.date(offer.endDate)}',
                    style: Theme.of(context).textTheme.bodyMedium,
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }

  String _offerKind(Offer offer) => offer.isCoupon ? 'Персональный купон' : 'Активная акция';

  String _discountText(Offer offer) {
    if (offer.discountValue <= 0) return 'Без скидки';
    if (offer.discountType == 'Percent') return 'Скидка ${AppFormatters.bonus(offer.discountValue)}%';
    return 'Скидка ${AppFormatters.money(offer.discountValue)}';
  }

  String _bonusText(Offer offer) {
    if (offer.bonusValue <= 0) return 'Без доп. бонусов';
    if (offer.bonusAccrualType == 'Percent') return '+${AppFormatters.bonus(offer.bonusValue)}% бонусами';
    return '+${AppFormatters.bonus(offer.bonusValue)} бонусов';
  }

  String _applicabilityText(Offer offer) {
    switch (offer.applicability) {
      case 'Product':
        final name = offer.targetProductName ?? offer.targetText;
        return name == null || name.trim().isEmpty
            ? 'На товар №${offer.targetProductId ?? '-'}'
            : 'На товар: $name';
      case 'Category':
        final name = offer.targetCategoryName ?? offer.targetText;
        return name == null || name.trim().isEmpty
            ? 'На категорию №${offer.targetCategoryId ?? '-'}'
            : 'Категория: $name';
      case 'AllReceipt':
        return 'На весь чек';
      default:
        return offer.targetText ?? offer.applicability;
    }
  }
}

class _Badge extends StatelessWidget {
  final IconData icon;
  final String text;

  const _Badge({required this.icon, required this.text});

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
      decoration: BoxDecoration(
        color: Theme.of(context).colorScheme.surfaceContainerHighest,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 16),
          const SizedBox(width: 6),
          Text(text, style: Theme.of(context).textTheme.bodyMedium),
        ],
      ),
    );
  }
}
